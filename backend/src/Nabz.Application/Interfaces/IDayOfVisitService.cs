/*
 File: backend/src/Nabz.Application/Interfaces/IDayOfVisitService.cs
 Description: UC-ADM-42 / OWN-15 / SPC-24 / RCP-03/05/07 — روزمراجعه + ops نوشتنی موج ۸
 Parent Dependencies: —
 */

namespace Nabz.Application.Interfaces;

public record DayVisitStationDto(
    Guid Id,
    Guid PatientId,
    DateOnly VisitDate,
    string RoomCode,
    string TitleFa,
    int StepOrder,
    string Status,
    DateTime? CheckedInAt,
    DateTime? CalledAt,
    string? PatientFullName = null);

public record OpsCheckInNewRequest(
    Guid ClinicId,
    string NationalId,
    string Gender,
    IReadOnlyList<string> StationCodes,
    string? FirstName = null,
    string? LastName = null,
    string? Phone = null,
    string? PathwayTitle = null);

public record OpsCheckInNewResult(
    Guid PatientId,
    string QrToken,
    string FullName,
    IReadOnlyList<DayVisitStationDto> Stations);

public interface IDayOfVisitService
{
    /// <summary>از pathway عضو، ایستگاه‌های روز را برای بیمار لینک‌شده می‌سازد (idempotent).</summary>
    Task<IReadOnlyList<DayVisitStationDto>> EnsureDayItineraryForMemberAsync(
        Guid memberId, DateOnly? visitDate = null, CancellationToken ct = default);

    /// <summary>UC-RCP-03 — پذیرش روز از عضو قرارداد + itinerary از کد اتاق‌ها.</summary>
    Task<OpsCheckInNewResult> CheckInNewAsync(OpsCheckInNewRequest request, CancellationToken ct = default);

    /// <summary>UC-RCP-05 — جابه‌جایی ترتیب ایستگاه‌های همان بیمار/روز (Guid).</summary>
    Task<IReadOnlyList<DayVisitStationDto>> ReorderPatientStationsAsync(
        Guid patientId, IReadOnlyList<Guid> orderedStationIds, CancellationToken ct = default);

    /// <summary>UC-RCP-07 — افزودن/فعال‌سازی ایستگاه اتاق پزشک به‌عنوان waiting.</summary>
    Task<DayVisitStationDto> AssignDoctorRoomAsync(
        Guid patientId, string roomCode, string? titleFa = null, CancellationToken ct = default);

    Task<IReadOnlyList<DayVisitStationDto>> ListByPatientAsync(
        Guid patientId, DateOnly? visitDate = null, CancellationToken ct = default);

    Task<IReadOnlyList<DayVisitStationDto>> ListQueueAsync(
        Guid clinicId, string roomCode, DateOnly? visitDate = null, CancellationToken ct = default);

    Task<DayVisitStationDto> CheckInAsync(Guid stationId, Guid actingUserId, CancellationToken ct = default);
    Task<DayVisitStationDto> CallAsync(Guid stationId, Guid actingUserId, CancellationToken ct = default);

    /// <summary>پذیرش — علامت انجام‌شده بدون فراخوان پزشک؛ ایستگاه بعدی Waiting می‌شود.</summary>
    Task<IReadOnlyList<DayVisitStationDto>> CompleteStationAsync(
        Guid stationId, Guid actingUserId, CancellationToken ct = default);
}
