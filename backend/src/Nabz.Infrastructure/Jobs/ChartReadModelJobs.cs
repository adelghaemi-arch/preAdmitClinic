/*
 File: backend/src/Nabz.Infrastructure/Jobs/ChartReadModelJobs.cs
 Description: جاب‌های Hangfire برای rebuild بی‌صدای shell chart و خلاصهٔ بالینی
 Parent Dependencies: IPatientService, Hangfire
 */

using Hangfire;
using Nabz.Application.Interfaces;

namespace Nabz.Infrastructure.Jobs;

public sealed class ChartReadModelJobs(IPatientService patients)
{
    [AutomaticRetry(Attempts = 3)]
    [DisableConcurrentExecution(timeoutInSeconds: 60)]
    public Task RebuildAsync(Guid patientId, CancellationToken ct)
        => patients.RebuildChartReadModelAsync(patientId, ct);

    /// <summary>catch-up دوره‌ای — جدول خالی/کهنه shell را بی‌صدا پر می‌کند.</summary>
    [AutomaticRetry(Attempts = 1)]
    [DisableConcurrentExecution(timeoutInSeconds: 120)]
    public Task<int> CatchUpAsync(CancellationToken ct)
        => patients.EnqueueStaleChartReadModelsAsync(50, ct);

    [AutomaticRetry(Attempts = 3)]
    [DisableConcurrentExecution(timeoutInSeconds: 120)]
    public Task RebuildClinicalSummaryAsync(Guid responseId, CancellationToken ct)
        => patients.RebuildClinicalChartSummaryAsync(responseId, ct);

    /// <summary>catch-up دوره‌ای خلاصهٔ بالینی miss/stale.</summary>
    [AutomaticRetry(Attempts = 1)]
    [DisableConcurrentExecution(timeoutInSeconds: 180)]
    public Task<int> CatchUpClinicalSummariesAsync(CancellationToken ct)
        => patients.EnqueueStaleClinicalChartSummariesAsync(50, ct);
}
