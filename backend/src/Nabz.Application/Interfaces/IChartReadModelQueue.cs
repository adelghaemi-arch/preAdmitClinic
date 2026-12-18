/*
 File: backend/src/Nabz.Application/Interfaces/IChartReadModelQueue.cs
 Description: صف بی‌صدا برای rebuild جدول فلت پرونده پزشک و خلاصهٔ بالینی
 Parent Dependencies: —
 */

namespace Nabz.Application.Interfaces;

public interface IChartReadModelQueue
{
    /// <summary>Enqueue یک بیمار؛ تکراری هم‌زمان مجاز است (جاب با قفل per-patient).</summary>
    void EnqueueRebuild(Guid patientId);

    /// <summary>Enqueue خلاصهٔ یک FormResponse بالینی.</summary>
    void EnqueueClinicalSummaryRebuild(Guid responseId);
}
