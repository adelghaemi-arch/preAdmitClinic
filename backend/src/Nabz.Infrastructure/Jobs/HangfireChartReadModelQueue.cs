/*
 File: backend/src/Nabz.Infrastructure/Jobs/HangfireChartReadModelQueue.cs
 Description: Enqueue rebuild پرونده و خلاصهٔ بالینی از طریق Hangfire
 Parent Dependencies: IChartReadModelQueue, Hangfire
 */

using Hangfire;
using Nabz.Application.Interfaces;

namespace Nabz.Infrastructure.Jobs;

public sealed class HangfireChartReadModelQueue : IChartReadModelQueue
{
    public void EnqueueRebuild(Guid patientId)
    {
        if (patientId == Guid.Empty) return;
        try
        {
            // قبل از UseHangfireServer یا در تست بدون storage
            if (JobStorage.Current is null) return;
            BackgroundJob.Enqueue<ChartReadModelJobs>(j => j.RebuildAsync(patientId, CancellationToken.None));
        }
        catch (InvalidOperationException)
        {
            // Hangfire هنوز پیکربندی نشده
        }
    }

    public void EnqueueClinicalSummaryRebuild(Guid responseId)
    {
        if (responseId == Guid.Empty) return;
        try
        {
            if (JobStorage.Current is null) return;
            BackgroundJob.Enqueue<ChartReadModelJobs>(
                j => j.RebuildClinicalSummaryAsync(responseId, CancellationToken.None));
        }
        catch (InvalidOperationException)
        {
        }
    }
}
