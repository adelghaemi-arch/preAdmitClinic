/*
 File: backend/src/Nabz.Domain/Entities/ContractDayQuota.cs
 Description: سقف نوبت روزانه قرارداد — UC-ADM-40
 Parent Dependencies: EntityBase, CorporateContract
 */

using Nabz.Domain.Common;

namespace Nabz.Domain.Entities;

/// <summary>یکتایی per (ContractId, Date).</summary>
public class ContractDayQuota : EntityBase
{
    public Guid ContractId { get; set; }
    public CorporateContract Contract { get; set; } = null!;
    public DateOnly Date { get; set; }
    public int TotalCap { get; set; } = 20;
    /// <summary>همه | مرد | زن</summary>
    public string GenderFilter { get; set; } = "همه";
    public int? MinAge { get; set; }
    public int? MaxAge { get; set; }
    /// <summary>age_desc | onboarded_first | roster_order | department_balanced</summary>
    public string FillFormula { get; set; } = "age_desc";
    public string? Notes { get; set; }
}
