/*
 File: backend/src/Nabz.Domain/Entities/FormEntities.cs
 Description: تعریف فرم پیش‌پذیرش/بالینی، کانال Active/Preview، پاسخ با FormVersion، visit، concept
 Parent Dependencies: FormPublishStatus, FormResponseStatus, FormKind, FormOwnerScope
 */

using Nabz.Domain.Common;
using Nabz.Domain.Enums;

namespace Nabz.Domain.Entities;

public class FormDefinition : EntityBase
{
    public Guid ClinicId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public int Version { get; set; } = 1;
    public FormPublishStatus Status { get; set; } = FormPublishStatus.Draft;
    public int SortOrder { get; set; }
    public string? WarningText { get; set; }
    /// <summary>JSON مخاطب هدف (جنسیت/سن/وضعیت تأهل).</summary>
    public string TargetAudienceJson { get; set; } = "{}";

    // پیش‌فرض PreAdmit تا ردیف‌های قدیمی و seed بدون تغییر رفتار بمانند
    public FormKind Kind { get; set; } = FormKind.PreAdmit;
    public FormOwnerScope OwnerScope { get; set; } = FormOwnerScope.Clinic;
    /// <summary>فقط برای Scope=Specialist؛ فرم کلینیک null است — مسیر create جدید ممنوع است.</summary>
    public Guid? OwnerUserId { get; set; }

    /// <summary>JSON آرایهٔ کد تخصص پیشنهادی (مثلاً ["cardio"])؛ خالی/null = عمومی. فقط Clinical معنا دارد.</summary>
    public string? SpecialtyTagsJson { get; set; }

    public ICollection<FormSection> Sections { get; set; } = new List<FormSection>();
    public ICollection<FormItem> Items { get; set; } = new List<FormItem>();
}

/// <summary>اشاره‌گر کانال Active/Preview برای یک Code منطقی در کلینیک.</summary>
public class FormChannelPointer : EntityBase
{
    public Guid ClinicId { get; set; }
    public FormKind Kind { get; set; }
    public string Code { get; set; } = string.Empty;
    public Guid? ActiveFormDefinitionId { get; set; }
    public FormDefinition? ActiveFormDefinition { get; set; }
    public Guid? PreviewFormDefinitionId { get; set; }
    public FormDefinition? PreviewFormDefinition { get; set; }
}

public class FormSection : EntityBase
{
    public Guid FormId { get; set; }
    public FormDefinition Form { get; set; } = null!;
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public string? TimeWindowHint { get; set; }
    public string? GuideText { get; set; }
}

public class FormItem : EntityBase
{
    public Guid FormId { get; set; }
    public FormDefinition Form { get; set; } = null!;
    public Guid SectionId { get; set; }
    public FormSection Section { get; set; } = null!;
    public string Code { get; set; } = string.Empty;
    public string LabelFa { get; set; } = string.Empty;
    public string InputType { get; set; } = "yn_unk";
    public bool Required { get; set; }
    public int SortOrder { get; set; }
    public string VisibilityRulesJson { get; set; } = "[]";
    public string? HelpText { get; set; }
    public string NotesPolicy { get; set; } = "never";
    public string? PrefillFromPatient { get; set; }
    public bool ReadOnlyIfPrefill { get; set; }
    public string? SelectOptionsJson { get; set; }
    public string CodingJson { get; set; } = "{}";
}

public class FormResponse : EntityBase
{
    public Guid PatientId { get; set; }
    public Patient Patient { get; set; } = null!;
    public Guid FormId { get; set; }
    public FormDefinition Form { get; set; } = null!;
    public string FormCode { get; set; } = string.Empty;
    /// <summary>نسخهٔ تعریف در لحظهٔ ذخیره — برای PDF/chart حتی پس از تعویض Active.</summary>
    public int FormVersion { get; set; }
    public FormResponseStatus Status { get; set; } = FormResponseStatus.Draft;
    public DateTime? SubmittedAt { get; set; }

    /// <summary>نویسنده پاسخ بالینی؛ پیش‌پذیرش null می‌ماند.</summary>
    public Guid? AuthorUserId { get; set; }
    /// <summary>جلسه ویزیت بالینی؛ پیش‌پذیرش null می‌ماند.</summary>
    public Guid? VisitId { get; set; }
    public ClinicalVisit? Visit { get; set; }

    /// <summary>فقط Clinical: پزشک آیتم‌های مخفی‌شده با visibilityRules را برای این پاسخ عمداً نمایان کرده است.</summary>
    public bool IncludeAudienceHidden { get; set; }

    public ICollection<FormAnswer> Answers { get; set; } = new List<FormAnswer>();
}

public class FormAnswer : EntityBase
{
    public Guid ResponseId { get; set; }
    public FormResponse Response { get; set; } = null!;
    public string ItemCode { get; set; } = string.Empty;
    public string? ValueCode { get; set; }
    public string? ValueRaw { get; set; }
    public string? Notes { get; set; }
    public bool SkippedByRule { get; set; }
}

/// <summary>ظرف جلسه ویزیت برای پاسخ‌های بالینی — مستقل از VisitStation صف.</summary>
public class ClinicalVisit : EntityBase
{
    public Guid ClinicId { get; set; }
    public Guid PatientId { get; set; }
    public Patient Patient { get; set; } = null!;
    public Guid OpenedByUserId { get; set; }
    public DateTime OpenedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ClosedAt { get; set; }

    // UC-SPC-23 — لینک اختیاری به HisReception؛ اجبار نیست
    public string? ExternalHisReceptionId { get; set; }
    public string? HisInsuranceExternalId { get; set; }

    public ICollection<FormResponse> Responses { get; set; } = new List<FormResponse>();
}

/// <summary>آخرین مقدار مفهوم کدگذاری‌شده روی پرونده بیمار برای hydrate بین‌فرمی.</summary>
public class PatientConceptValue : EntityBase
{
    public Guid PatientId { get; set; }
    public Patient Patient { get; set; } = null!;
    public string ConceptKey { get; set; } = string.Empty;
    public string System { get; set; } = string.Empty;
    public string? ValueCode { get; set; }
    public string? ValueRaw { get; set; }
    public string? Notes { get; set; }
    public Guid? SourceResponseId { get; set; }
    public Guid UpdatedByUserId { get; set; }
}
