/*
 File: backend/src/Nabz.Domain/Entities/ReportTemplate.cs
 Description: قالب گزارش قطعی EMR سطح کلینیک (DefinitionJson ساختاریافته)
 Parent Dependencies: EntityBase, ReportTemplateStatus
 */

using Nabz.Domain.Common;
using Nabz.Domain.Enums;

namespace Nabz.Domain.Entities;

/// <summary>
/// قالب گزارش پروندهٔ بیمار — اجرای قطعی؛ خلاصهٔ هوشمند فقط stub در DefinitionJson.
/// </summary>
public class ReportTemplate : EntityBase
{
    public Guid ClinicId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public int Version { get; set; } = 1;
    public ReportTemplateStatus Status { get; set; } = ReportTemplateStatus.Draft;

    /// <summary>JSON اسکیمای قالب (parameters / dataSources / blocks).</summary>
    public string DefinitionJson { get; set; } = "{}";

    /// <summary>شناسهٔ نمایشی بازیگر سازنده/ویرایش‌کننده (موبایل یا نام)؛ نه اعتماد به body کلاینت.</summary>
    public string CreatedByActor { get; set; } = string.Empty;
}
