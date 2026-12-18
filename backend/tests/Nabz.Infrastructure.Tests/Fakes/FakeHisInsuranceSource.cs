/*
 File: backend/tests/Nabz.Infrastructure.Tests/Fakes/FakeHisInsuranceSource.cs
 Description: منبع جعلی بیمه/بیمار/مراجعه HIS — ExternalId محور
 Parent Dependencies: IHisInsuranceSource
 */

using Nabz.Application.Interfaces;

namespace Nabz.Infrastructure.Tests.Fakes;

public sealed class FakeHisInsuranceSource : IHisInsuranceSource
{
    public List<HisInsuranceSourceRow> Insurances { get; } = [];
    public List<(string InsuranceExternalId, HisInsurancePatientRow Patient)> Patients { get; } = [];
    public List<(string InsuranceExternalId, HisReceptionSourceRow Reception)> Receptions { get; } = [];
    public List<HisCatalogSourceRow> Catalog { get; } = [];
    public List<HisReceptionResultSourceRow> ReceptionResults { get; } = [];
    public string? ReceptionResultsWarning { get; set; }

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

    public Task<IReadOnlyList<HisReceptionSourceRow>> FetchReceptionsByInsuranceAsync(
        Guid clinicId,
        string insuranceExternalId,
        DateOnly? receptionFrom,
        DateOnly? receptionTo,
        CancellationToken ct = default)
    {
        var ext = insuranceExternalId.Trim();
        IEnumerable<HisReceptionSourceRow> q = Receptions
            .Where(x => string.Equals(x.InsuranceExternalId, ext, StringComparison.OrdinalIgnoreCase))
            .Select(x => x.Reception);
        if (receptionFrom is not null)
            q = q.Where(x => x.ReceptionDate is null || x.ReceptionDate >= receptionFrom);
        if (receptionTo is not null)
            q = q.Where(x => x.ReceptionDate is null || x.ReceptionDate <= receptionTo);
        return Task.FromResult<IReadOnlyList<HisReceptionSourceRow>>(q.ToList());
    }

    public Task<IReadOnlyList<HisCatalogSourceRow>> FetchCatalogAsync(Guid clinicId, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<HisCatalogSourceRow>>(Catalog.ToList());

    public Task<(IReadOnlyList<HisReceptionResultSourceRow> Rows, string? Warning)> FetchReceptionResultsAsync(
        Guid clinicId, string externalReceptionId, CancellationToken ct = default)
    {
        var rid = externalReceptionId.Trim();
        IReadOnlyList<HisReceptionResultSourceRow> rows = ReceptionResults
            .Where(x => string.Equals(x.ExternalReceptionId, rid, StringComparison.OrdinalIgnoreCase))
            .ToList();
        return Task.FromResult((rows, ReceptionResultsWarning));
    }
}
