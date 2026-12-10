/*
 File: backend/src/Nabz.Infrastructure/Integrations/ConfigurableHisInsuranceSource.cs
 Description: منبع بیمه HIS موقت از Options — ExternalId الزامی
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
}
