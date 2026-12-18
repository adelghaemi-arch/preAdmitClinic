/*
 File: backend/src/Nabz.Domain/Entities/HisReceptionResult.cs
 Description: اسکلت نتیجهٔ مراجعه HIS — UC-ADM-39؛ تا orders_performed غایب است از seed پر می‌شود
 Parent Dependencies: EntityBase, Clinic
 */

using Nabz.Domain.Common;

namespace Nabz.Domain.Entities;

/// <summary>یکتا per (ClinicId, ExternalReceptionId, ExternalLineId).</summary>
public class HisReceptionResult : EntityBase
{
    public Guid ClinicId { get; set; }
    public Clinic Clinic { get; set; } = null!;

    public string ExternalReceptionId { get; set; } = string.Empty;
    public string ExternalLineId { get; set; } = string.Empty;

    public string? ServiceExternalId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? DomainRaw { get; set; }
    public string? StatusRaw { get; set; }
    public string? ValueRaw { get; set; }

    public DateTime? LastSyncedAt { get; set; }
}
