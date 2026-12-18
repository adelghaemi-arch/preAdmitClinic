/*
 File: backend/tests/Nabz.Infrastructure.Tests/Support/NoOpChartReadModelQueue.cs
 Description: صف خالی برای تست‌های بدون Hangfire
 Parent Dependencies: IChartReadModelQueue
 */

using Nabz.Application.Interfaces;

namespace Nabz.Infrastructure.Tests.Support;

public sealed class NoOpChartReadModelQueue : IChartReadModelQueue
{
    public void EnqueueRebuild(Guid patientId) { }
    public void EnqueueClinicalSummaryRebuild(Guid responseId) { }
}
