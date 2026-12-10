/*
 File: backend/tests/Nabz.Infrastructure.Tests/Fakes/FakeHisInsuranceSource.cs
 Description: منبع جعلی بیمه/بیمار HIS — ExternalId محور
 Parent Dependencies: IHisInsuranceSource
 */

using Nabz.Application.Interfaces;

namespace Nabz.Infrastructure.Tests.Fakes;

public sealed class FakeHisInsuranceSource : IHisInsuranceSource
{
    public List<HisInsuranceSourceRow> Insurances { get; } = [];
    public List<(string InsuranceExternalId, HisInsurancePatientRow Patient)> Patients { get; } = [];

    public Task<IReadOnlyList<HisInsuranceSourceRow>> FetchInsurancesAsync(
        Guid clinicId, DateTime? sinceUtc, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<HisInsuranceSourceRow>>(Insurances.ToList());

    public Task<IReadOnlyList<HisInsurancePatientRow>> FetchPatientsByInsuranceAsync(
        Guid clinicId, string insuranceExternalId, DateTime? sinceUtc, CancellationToken ct = default)
    {
        var ext = insuranceExternalId.Trim();
        IReadOnlyList<HisInsurancePatientRow> rows = Patients
            .Where(x => string.Equals(x.InsuranceExternalId, ext, StringComparison.OrdinalIgnoreCase))
            .Select(x => x.Patient)
            .ToList();
        return Task.FromResult(rows);
    }
}
