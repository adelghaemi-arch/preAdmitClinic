/*
 File: backend/src/Nabz.Infrastructure/Services/DayOfVisitService.cs
 Description: itinerary روز؛ چک‌این/فراخوان؛ ops پذیرش موج ۸ (RCP-03/05/07)
 Parent Dependencies: IDayVisitStationRepository, IPatientService, IContractRepository
 */

using Nabz.Application.Abstractions;
using Nabz.Application.Identity;
using Nabz.Application.Interfaces;
using Nabz.Application.Interfaces.Repositories;
using Nabz.Domain.Entities;

namespace Nabz.Infrastructure.Services;

public sealed class DayOfVisitService(
    IDayVisitStationRepository stations,
    IContractRepository contracts,
    IPatientRepository patients,
    IPathwayCatalogRepository pathways,
    IUserRepository users,
    IPatientService patientService,
    ICompanionLinkService companionLinks,
    IUnitOfWork uow) : IDayOfVisitService
{
    public async Task<IReadOnlyList<DayVisitStationDto>> EnsureDayItineraryForMemberAsync(
        Guid memberId, DateOnly? visitDate = null, CancellationToken ct = default)
    {
        var member = await contracts.GetMemberByIdAsync(memberId, ct)
            ?? throw new InvalidOperationException("عضو یافت نشد.");
        if (member.LinkedPatientId is not Guid patientId)
            throw new InvalidOperationException("ابتدا عضو را به کلینیک بپذیرید.");

        var patient = await patients.GetByIdAsync(patientId, ct)
            ?? throw new InvalidOperationException("بیمار یافت نشد.");
        var day = visitDate ?? member.ScheduledVisitDate ?? DateOnly.FromDateTime(DateTime.UtcNow);

        var existing = await stations.ListByPatientDateAsync(patientId, day, ct);
        if (existing.Count > 0)
            return existing.OrderBy(x => x.StepOrder).Select(x => Map(x)).ToList();

        var code = (member.AssignedPathwayCode ?? "").Trim();
        var pathway = string.IsNullOrEmpty(code) ? null : await pathways.GetByCodeAsync(code, includeStations: true, ct);
        var defs = pathway?.Stations?.OrderBy(s => s.StepOrder).ToList() ?? [];
        if (defs.Count == 0)
        {
            defs =
            [
                new PathwayStationDef
                {
                    RoomCode = "GEN",
                    TitleFa = "پذیرش روز",
                    StepOrder = 1
                }
            ];
        }

        var created = await CreateStationsFromDefsAsync(patient.ClinicId, patientId, day, defs, ct);
        await MarkMemberCheckedInAsync(member, ct);
        await uow.SaveChangesAsync(ct);
        return created.OrderBy(x => x.StepOrder).Select(x => Map(x)).ToList();
    }

    public async Task<OpsCheckInNewResult> CheckInNewAsync(
        OpsCheckInNewRequest request, CancellationToken ct = default)
    {
        var nid = IranNationalId.Normalize(request.NationalId);
        if (string.IsNullOrWhiteSpace(nid))
            throw new InvalidOperationException("کد ملی معتبر نیست.");
        if (request.Gender is not ("مرد" or "زن"))
            throw new InvalidOperationException("جنسیت باید مرد یا زن باشد.");
        var codes = (request.StationCodes ?? [])
            .Select(c => (c ?? "").Trim().ToUpperInvariant())
            .Where(c => c.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (codes.Count == 0)
            throw new InvalidOperationException("حداقل یک ایستگاه الزامی است.");

        var member = await contracts.FindActiveMemberByNationalIdAsync(request.ClinicId, nid, ct)
            ?? throw new InvalidOperationException(
                "کد ملی شما در هیچ قراردادی یافت نشد. لطفا با سازمان خود جهت ثبت اطلاعات تماس حاصل فرمایید.");

        // همگام جنسیت روی Person در صورت خالی بودن
        if (member.Person is not null && string.IsNullOrWhiteSpace(member.Person.Gender))
            member.Person.Gender = request.Gender;

        var patientDto = await patientService.AdmitContractMemberAsync(member.Id, ct);
        var patient = await patients.GetByIdAsync(patientDto.Id, ct)
            ?? throw new InvalidOperationException("پرونده بیمار پس از پذیرش یافت نشد.");

        var day = DateOnly.FromDateTime(DateTime.UtcNow);
        var existing = await stations.ListByPatientDateAsync(patient.Id, day, ct);
        IReadOnlyList<DayVisitStation> rows;
        if (existing.Count > 0)
        {
            rows = existing;
        }
        else
        {
            var defs = codes.Select((c, i) => new PathwayStationDef
            {
                RoomCode = c,
                TitleFa = c,
                StepOrder = i + 1
            }).ToList();
            rows = await CreateStationsFromDefsAsync(patient.ClinicId, patient.Id, day, defs, ct);
            // عضو را دوباره بگیر — Admit ممکن است reference را عوض کرده باشد
            var refreshed = await contracts.GetMemberByIdAsync(member.Id, ct);
            if (refreshed is not null)
                await MarkMemberCheckedInAsync(refreshed, ct);
            await uow.SaveChangesAsync(ct);
        }

        var qr = string.IsNullOrWhiteSpace(patient.QrToken)
            ? Guid.NewGuid().ToString("N")
            : patient.QrToken;
        if (string.IsNullOrWhiteSpace(patient.QrToken))
        {
            patient.QrToken = qr;
            await uow.SaveChangesAsync(ct);
        }

        var name = PersonName.Display(patient.Person?.FirstName ?? request.FirstName, patient.Person?.LastName ?? request.LastName);
        return new OpsCheckInNewResult(
            patient.Id,
            qr,
            name,
            rows.OrderBy(x => x.StepOrder).Select(x => Map(x, name)).ToList());
    }

    public async Task<IReadOnlyList<DayVisitStationDto>> ReorderPatientStationsAsync(
        Guid patientId, IReadOnlyList<Guid> orderedStationIds, CancellationToken ct = default)
    {
        if (orderedStationIds is null || orderedStationIds.Count == 0)
            throw new InvalidOperationException("فهرست ایستگاه خالی است.");

        var day = DateOnly.FromDateTime(DateTime.UtcNow);
        var rows = await stations.ListByPatientDateAsync(patientId, day, ct);
        if (rows.Count == 0)
            throw new InvalidOperationException("ایستگاه روز برای بیمار یافت نشد.");

        var byId = rows.ToDictionary(x => x.Id);
        if (orderedStationIds.Count != rows.Count || orderedStationIds.Any(id => !byId.ContainsKey(id)))
            throw new InvalidOperationException("فهرست ایستگاه با مسیر روز هم‌خوان نیست.");

        // ایندکس یکتای (PatientId, VisitDate, StepOrder): جابه‌جایی مستقیم ۱↔۲ در یک Save باعث وابستگی دایره‌ای می‌شود
        const int tempBase = 10_000;
        for (var i = 0; i < orderedStationIds.Count; i++)
        {
            var row = byId[orderedStationIds[i]];
            // completed هم در فهرست می‌آید تا مجموعه با ایندکس یکی بماند؛ فقط order موقت می‌گیرد
            row.StepOrder = tempBase + i + 1;
            row.UpdatedAt = DateTime.UtcNow;
        }
        await uow.SaveChangesAsync(ct);

        for (var i = 0; i < orderedStationIds.Count; i++)
        {
            var row = byId[orderedStationIds[i]];
            row.StepOrder = i + 1;
            row.UpdatedAt = DateTime.UtcNow;
        }

        // اولین غیرcompleted باید waiting باشد اگر هیچ waiting/in_progress/checked_in نباشد
        var active = rows
            .Where(x => x.Status is not DayVisitStationStatuses.Completed)
            .OrderBy(x => x.StepOrder)
            .ToList();
        var hasFocus = active.Any(x =>
            x.Status is DayVisitStationStatuses.Waiting or DayVisitStationStatuses.CheckedIn
                or DayVisitStationStatuses.InProgress);
        if (!hasFocus && active.Count > 0)
        {
            active[0].Status = DayVisitStationStatuses.Waiting;
            active[0].UpdatedAt = DateTime.UtcNow;
            foreach (var rest in active.Skip(1).Where(x => x.Status == DayVisitStationStatuses.Waiting))
            {
                rest.Status = DayVisitStationStatuses.Pending;
                rest.UpdatedAt = DateTime.UtcNow;
            }
        }

        await uow.SaveChangesAsync(ct);
        return rows.OrderBy(x => x.StepOrder).Select(x => Map(x)).ToList();
    }

    public async Task<DayVisitStationDto> AssignDoctorRoomAsync(
        Guid patientId, string roomCode, string? titleFa = null, CancellationToken ct = default)
    {
        var code = (roomCode ?? "").Trim();
        if (code.Length == 0)
            throw new InvalidOperationException("کد اتاق الزامی است.");

        var patient = await patients.GetByIdAsync(patientId, ct)
            ?? throw new InvalidOperationException("بیمار یافت نشد.");
        var day = DateOnly.FromDateTime(DateTime.UtcNow);
        var rows = await stations.ListByPatientDateAsync(patientId, day, ct);
        var existing = rows.FirstOrDefault(x =>
            string.Equals(x.RoomCode, code, StringComparison.OrdinalIgnoreCase));

        if (existing is not null)
        {
            if (existing.Status == DayVisitStationStatuses.Completed)
                throw new InvalidOperationException("ایستگاه این اتاق امروز تمام شده است.");
            // فعال کردن صف اتاق هدف
            existing.Status = DayVisitStationStatuses.Waiting;
            existing.UpdatedAt = DateTime.UtcNow;
            await uow.SaveChangesAsync(ct);
            return Map(existing);
        }

        var nextOrder = rows.Count == 0 ? 1 : rows.Max(x => x.StepOrder) + 1;
        var row = new DayVisitStation
        {
            ClinicId = patient.ClinicId,
            PatientId = patientId,
            VisitDate = day,
            RoomCode = code,
            TitleFa = string.IsNullOrWhiteSpace(titleFa) ? code : titleFa.Trim(),
            StepOrder = nextOrder,
            Status = DayVisitStationStatuses.Waiting
        };
        await stations.AddAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        return Map(row);
    }

    public async Task<IReadOnlyList<DayVisitStationDto>> ListByPatientAsync(
        Guid patientId, DateOnly? visitDate = null, CancellationToken ct = default)
    {
        var day = visitDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var rows = await stations.ListByPatientDateAsync(patientId, day, ct);
        return rows.OrderBy(x => x.StepOrder).Select(x => Map(x)).ToList();
    }

    public async Task<IReadOnlyList<DayVisitStationDto>> ListQueueAsync(
        Guid clinicId, string roomCode, DateOnly? visitDate = null, CancellationToken ct = default)
    {
        var day = visitDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var code = (roomCode ?? "").Trim();
        if (code.Length == 0) return [];
        var rows = await stations.ListQueueAsync(clinicId, code, day, ct);
        var result = new List<DayVisitStationDto>();
        foreach (var r in rows.OrderBy(x => x.StepOrder).ThenBy(x => x.CreatedAt))
        {
            var p = r.Patient?.Person;
            var name = p is null ? null : PersonName.Display(p.FirstName, p.LastName);
            result.Add(Map(r, name));
        }
        return result;
    }

    public async Task<DayVisitStationDto> CheckInAsync(
        Guid stationId, Guid actingUserId, CancellationToken ct = default)
    {
        var row = await stations.GetByIdAsync(stationId, ct)
            ?? throw new InvalidOperationException("ایستگاه یافت نشد.");
        _ = await users.GetByIdAsync(actingUserId, ct)
            ?? throw new InvalidOperationException("کاربر یافت نشد.");
        var patient = await patients.GetByIdAsync(row.PatientId, ct)
            ?? throw new InvalidOperationException("بیمار یافت نشد.");

        // UC-CMP-07 — مالک پرونده، لینک manage، یا Admin/Platform
        if (!await companionLinks.CanManagePatientAsync(actingUserId, patient.Id, ct))
            throw new InvalidOperationException("دسترسی شما به این پرونده فقط پیگیری است یا لینک ندارید.");

        if (row.Status is DayVisitStationStatuses.CheckedIn or DayVisitStationStatuses.InProgress
            or DayVisitStationStatuses.Completed)
            return Map(row);

        if (row.Status is not (DayVisitStationStatuses.Waiting or DayVisitStationStatuses.Pending))
            throw new InvalidOperationException("وضعیت ایستگاه برای اعلام حضور مجاز نیست.");

        row.Status = DayVisitStationStatuses.CheckedIn;
        row.CheckedInAt = DateTime.UtcNow;
        row.UpdatedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync(ct);
        return Map(row);
    }

    public async Task<DayVisitStationDto> CallAsync(
        Guid stationId, Guid actingUserId, CancellationToken ct = default)
    {
        var row = await stations.GetByIdAsync(stationId, ct)
            ?? throw new InvalidOperationException("ایستگاه یافت نشد.");

        if (row.Status is DayVisitStationStatuses.Completed)
            throw new InvalidOperationException("ایستگاه تمام شده است.");

        if (row.Status is not (DayVisitStationStatuses.Waiting or DayVisitStationStatuses.CheckedIn))
            throw new InvalidOperationException("بیمار برای فراخوان در وضعیت مناسب نیست.");

        row.Status = DayVisitStationStatuses.InProgress;
        row.CalledAt = DateTime.UtcNow;
        row.CalledByUserId = actingUserId;
        row.UpdatedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync(ct);
        return Map(row);
    }

    public async Task<IReadOnlyList<DayVisitStationDto>> CompleteStationAsync(
        Guid stationId, Guid actingUserId, CancellationToken ct = default)
    {
        _ = await users.GetByIdAsync(actingUserId, ct)
            ?? throw new InvalidOperationException("کاربر یافت نشد.");

        var row = await stations.GetByIdAsync(stationId, ct)
            ?? throw new InvalidOperationException("ایستگاه یافت نشد.");

        var day = row.VisitDate;
        var all = await stations.ListByPatientDateAsync(row.PatientId, day, ct);

        if (row.Status is not DayVisitStationStatuses.Completed)
        {
            row.Status = DayVisitStationStatuses.Completed;
            row.UpdatedAt = DateTime.UtcNow;
        }

        // اولین غیرcompleted بدون فوکوس → Waiting؛ بقیه waiting اضافی → Pending
        var active = all
            .Where(x => x.Status is not DayVisitStationStatuses.Completed)
            .OrderBy(x => x.StepOrder)
            .ToList();
        var hasFocus = active.Any(x =>
            x.Status is DayVisitStationStatuses.Waiting or DayVisitStationStatuses.CheckedIn
                or DayVisitStationStatuses.InProgress);
        if (!hasFocus && active.Count > 0)
        {
            active[0].Status = DayVisitStationStatuses.Waiting;
            active[0].UpdatedAt = DateTime.UtcNow;
            foreach (var rest in active.Skip(1).Where(x => x.Status == DayVisitStationStatuses.Waiting))
            {
                rest.Status = DayVisitStationStatuses.Pending;
                rest.UpdatedAt = DateTime.UtcNow;
            }
        }

        await uow.SaveChangesAsync(ct);
        return all.OrderBy(x => x.StepOrder).Select(x => Map(x)).ToList();
    }

    private async Task<List<DayVisitStation>> CreateStationsFromDefsAsync(
        Guid clinicId, Guid patientId, DateOnly day, List<PathwayStationDef> defs, CancellationToken ct)
    {
        var created = new List<DayVisitStation>();
        var first = true;
        foreach (var def in defs)
        {
            var row = new DayVisitStation
            {
                ClinicId = clinicId,
                PatientId = patientId,
                VisitDate = day,
                RoomCode = string.IsNullOrWhiteSpace(def.RoomCode) ? "GEN" : def.RoomCode.Trim(),
                TitleFa = string.IsNullOrWhiteSpace(def.TitleFa) ? def.RoomCode : def.TitleFa.Trim(),
                StepOrder = def.StepOrder > 0 ? def.StepOrder : created.Count + 1,
                Status = first ? DayVisitStationStatuses.Waiting : DayVisitStationStatuses.Pending
            };
            first = false;
            await stations.AddAsync(row, ct);
            created.Add(row);
        }
        return created;
    }

    private static Task MarkMemberCheckedInAsync(ContractMember member, CancellationToken ct)
    {
        if (member.AppointmentStatus is ContractAppointmentStatuses.Pinned
            or ContractAppointmentStatuses.AutoScheduled
            or ContractAppointmentStatuses.Unscheduled)
        {
            member.AppointmentStatus = ContractAppointmentStatuses.CheckedIn;
            member.UpdatedAt = DateTime.UtcNow;
        }
        return Task.CompletedTask;
    }

    private static DayVisitStationDto Map(DayVisitStation x, string? fullName = null) =>
        new(x.Id, x.PatientId, x.VisitDate, x.RoomCode, x.TitleFa, x.StepOrder, x.Status,
            x.CheckedInAt, x.CalledAt, fullName);
}
