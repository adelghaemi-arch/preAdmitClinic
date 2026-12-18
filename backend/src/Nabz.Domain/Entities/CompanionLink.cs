/*
 File: backend/src/Nabz.Domain/Entities/CompanionLink.cs
 Description: لینک همراه ↔ پرونده (UC-CMP-02/07 · UC-OWN-17)
 Parent Dependencies: EntityBase, User, Patient
 */

using Nabz.Domain.Common;

namespace Nabz.Domain.Entities;

/// <summary>اتصال حساب همراه به پرونده؛ permission=manage|follow.</summary>
public class CompanionLink : EntityBase
{
    public Guid CompanionUserId { get; set; }
    public User CompanionUser { get; set; } = null!;

    public Guid PatientId { get; set; }
    public Patient Patient { get; set; } = null!;

    /// <summary>self | child | parent | spouse | sibling | relative | other</summary>
    public string Relationship { get; set; } = "other";

    /// <summary>manage | follow</summary>
    public string Permission { get; set; } = "follow";

    public bool VisJourney { get; set; } = true;
    public bool VisResults { get; set; }
    public bool VisDiagnoses { get; set; }
    public bool VisMedications { get; set; }
    public bool VisAllergies { get; set; }
    public bool VisFamilyHistory { get; set; }
    public bool VisReports { get; set; }
    public bool VisClinicalIntake { get; set; }
}
