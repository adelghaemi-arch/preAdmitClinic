/*
 File: backend/src/Nabz.Infrastructure/Integrations/ConfigurableHisInsuranceSource.cs
 Description: منبع بیمه/بیمار/مراجعه HIS از Options وقتی ConnectionString خالی است
 Parent Dependencies: IHisInsuranceSource, HisIntegrationOptions
 */

using Microsoft.Extensions.Options;
using Nabz.Application.Interfaces;
using Nabz.Application.Options;

namespace Nabz.Infrastructure.Integrations;

public sealed class ConfigurableHisInsuranceSource(IOptions<HisIntegrationOptions> options) : IHisInsuranceSource
{
    public Task<IReadOnlyList<HisInsuranceSourceRow>> FetchInsurancesAsync(
        Guid clinicId, DateTime? sinceUtc, CancellationToken ct = default)
    {
        var seed = options.Value.SeedInsurances ?? [];
        IReadOnlyList<HisInsuranceSourceRow> rows = seed
            .Where(x => !string.IsNullOrWhiteSpace(x.ExternalId))
            .Select(x => new HisInsuranceSourceRow(
                x.ExternalId!.Trim(),
                string.IsNullOrWhiteSpace(x.Code) ? null : x.Code.Trim(),
                string.IsNullOrWhiteSpace(x.Title) ? x.ExternalId.Trim() : x.Title.Trim(),
                x.IsActive,
                x.IsDeleted))
            .ToList();
        return Task.FromResult(rows);
    }

    public Task<IReadOnlyList<HisInsurancePatientRow>> FetchPatientsByInsuranceAsync(
        Guid clinicId, string insuranceExternalId, DateTime? sinceUtc, CancellationToken ct = default)
    {
        var ext = insuranceExternalId.Trim();
        var seed = options.Value.SeedPatients ?? [];
        IReadOnlyList<HisInsurancePatientRow> rows = seed
            .Where(x => string.Equals(x.InsuranceExternalId?.Trim(), ext, StringComparison.OrdinalIgnoreCase)
                        && !string.IsNullOrWhiteSpace(x.NationalId))
            .Select(x => new HisInsurancePatientRow(
                string.IsNullOrWhiteSpace(x.ExternalId) ? x.NationalId!.Trim() : x.ExternalId.Trim(),
                x.NationalId!.Trim(),
                (x.FirstName ?? "").Trim(),
                (x.LastName ?? "").Trim(),
                x.Phone,
                x.BirthDateGregorian ?? x.BirthDate,
                string.IsNullOrWhiteSpace(x.BirthDateJalali) ? null : x.BirthDateJalali.Trim(),
                x.Gender,
                x.FatherName,
                x.PersonnelCode,
                x.MaritalStatus,
                x.Department,
                x.JobCategory,
                x.IsActive,
                x.IsDeleted))
            .ToList();
        return Task.FromResult(rows);
    }

    public Task<IReadOnlyList<HisReceptionSourceRow>> FetchReceptionsByInsuranceAsync(
        Guid clinicId,
        string insuranceExternalId,
        DateOnly? receptionFrom,
        DateOnly? receptionTo,
        CancellationToken ct = default)
    {
        var ext = insuranceExternalId.Trim();
        var seed = options.Value.SeedReceptions ?? [];
        IEnumerable<HisReceptionSeedRow> q = seed
            .Where(x => string.Equals(x.InsuranceExternalId?.Trim(), ext, StringComparison.OrdinalIgnoreCase)
                        && !string.IsNullOrWhiteSpace(x.ReceptionId));
        if (receptionFrom is not null)
            q = q.Where(x => x.ReceptionDate is null || x.ReceptionDate >= receptionFrom);
        if (receptionTo is not null)
            q = q.Where(x => x.ReceptionDate is null || x.ReceptionDate <= receptionTo);

        IReadOnlyList<HisReceptionSourceRow> rows = q
            .Select(x => new HisReceptionSourceRow(
                ExternalReceptionId: x.ReceptionId!.Trim(),
                NationalId: (x.NationalId ?? "").Trim(),
                FirstName: (x.FirstName ?? "").Trim(),
                LastName: (x.LastName ?? "").Trim(),
                Phone: x.Phone,
                GenderRaw: x.Gender,
                ReceptionDate: x.ReceptionDate,
                IsCancelled: x.IsCancel))
            .ToList();
        return Task.FromResult(rows);
    }

    public Task<IReadOnlyList<HisCatalogSourceRow>> FetchCatalogAsync(Guid clinicId, CancellationToken ct = default)
    {
        var seed = options.Value.SeedCatalog ?? [];
        IReadOnlyList<HisCatalogSourceRow> rows = seed
            .Where(x => !string.IsNullOrWhiteSpace(x.Kind) && !string.IsNullOrWhiteSpace(x.ExternalId))
            .Select(x => new HisCatalogSourceRow(
                x.Kind!.Trim(),
                x.ExternalId!.Trim(),
                string.IsNullOrWhiteSpace(x.Code) ? null : x.Code.Trim(),
                string.IsNullOrWhiteSpace(x.Title) ? x.ExternalId.Trim() : x.Title.Trim(),
                x.IsActive,
                string.IsNullOrWhiteSpace(x.ParentExternalId) ? null : x.ParentExternalId.Trim(),
                string.IsNullOrWhiteSpace(x.SecondaryExternalId) ? null : x.SecondaryExternalId.Trim()))
            .ToList();
        return Task.FromResult(rows);
    }

    public Task<(IReadOnlyList<HisReceptionResultSourceRow> Rows, string? Warning)> FetchReceptionResultsAsync(
        Guid clinicId, string externalReceptionId, CancellationToken ct = default)
    {
        var rid = externalReceptionId.Trim();
        var seed = options.Value.SeedReceptionResults ?? [];
        IReadOnlyList<HisReceptionResultSourceRow> rows = seed
            .Where(x => string.Equals(x.ExternalReceptionId?.Trim(), rid, StringComparison.OrdinalIgnoreCase)
                        && !string.IsNullOrWhiteSpace(x.ExternalLineId))
            .Select(x => new HisReceptionResultSourceRow(
                rid,
                x.ExternalLineId!.Trim(),
                string.IsNullOrWhiteSpace(x.ServiceExternalId) ? null : x.ServiceExternalId.Trim(),
                string.IsNullOrWhiteSpace(x.Title) ? x.ExternalLineId.Trim() : x.Title.Trim(),
                string.IsNullOrWhiteSpace(x.DomainRaw) ? null : x.DomainRaw.Trim(),
                string.IsNullOrWhiteSpace(x.StatusRaw) ? null : x.StatusRaw.Trim(),
                string.IsNullOrWhiteSpace(x.ValueRaw) ? null : x.ValueRaw.Trim()))
            .ToList();
        return Task.FromResult<(IReadOnlyList<HisReceptionResultSourceRow>, string?)>((rows, null));
    }
}
