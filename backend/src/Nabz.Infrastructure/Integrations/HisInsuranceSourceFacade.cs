/*
 File: backend/src/Nabz.Infrastructure/Integrations/HisInsuranceSourceFacade.cs
 Description: اگر CS بیمارستان باشد SQL فقط‌خواندنی؛ وگرنه seed Options
 Parent Dependencies: SqlHisInsuranceSource, ConfigurableHisInsuranceSource, IConfigurationHisConnection
 */

using Nabz.Application.Interfaces;

namespace Nabz.Infrastructure.Integrations;

public sealed class HisInsuranceSourceFacade(
    IConfigurationHisConnection connection,
    SqlHisInsuranceSource sqlSource,
    ConfigurableHisInsuranceSource seedSource) : IHisInsuranceSource
{
    private IHisInsuranceSource Active
        => string.IsNullOrWhiteSpace(connection.GetConnectionString()) ? seedSource : sqlSource;

    public Task<IReadOnlyList<HisInsuranceSourceRow>> FetchInsurancesAsync(
        Guid clinicId, DateTime? sinceUtc, CancellationToken ct = default)
        => Active.FetchInsurancesAsync(clinicId, sinceUtc, ct);

    public Task<IReadOnlyList<HisInsurancePatientRow>> FetchPatientsByInsuranceAsync(
        Guid clinicId, string insuranceExternalId, DateTime? sinceUtc, CancellationToken ct = default)
        => Active.FetchPatientsByInsuranceAsync(clinicId, insuranceExternalId, sinceUtc, ct);

    public Task<IReadOnlyList<HisReceptionSourceRow>> FetchReceptionsByInsuranceAsync(
        Guid clinicId,
        string insuranceExternalId,
        DateOnly? receptionFrom,
        DateOnly? receptionTo,
        CancellationToken ct = default)
        => Active.FetchReceptionsByInsuranceAsync(clinicId, insuranceExternalId, receptionFrom, receptionTo, ct);

    public Task<IReadOnlyList<HisCatalogSourceRow>> FetchCatalogAsync(Guid clinicId, CancellationToken ct = default)
        => Active.FetchCatalogAsync(clinicId, ct);

    public Task<(IReadOnlyList<HisReceptionResultSourceRow> Rows, string? Warning)> FetchReceptionResultsAsync(
        Guid clinicId, string externalReceptionId, CancellationToken ct = default)
        => Active.FetchReceptionResultsAsync(clinicId, externalReceptionId, ct);
}
