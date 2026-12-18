/*
 File: backend/src/Nabz.Application/Interfaces/IReportExecutionService.cs
 Description: اجرای قطعی قالب گزارش EMR (UC-SPC-14)؛ ستون جدول با هدر فارسی
 Parent Dependencies: ReportTemplateDefinition
 */

using System.Text.Json;

namespace Nabz.Application.Interfaces;

public record ExecuteReportRequest(
    Guid TemplateId,
    Guid PatientId,
    IReadOnlyDictionary<string, string>? Parameters = null);

public record ReportRenderColumnDto(string Key, string Header);

public record ReportRenderBlockDto(
    string Id,
    string Type,
    string? Title,
    /// <summary>متن نهایی text_template یا پیام stub.</summary>
    string? Text,
    IReadOnlyList<IReadOnlyDictionary<string, string>>? Rows,
    IReadOnlyList<ReportChartPointDto>? Series,
    IReadOnlyList<ReportGraphNodeDto>? Nodes,
    IReadOnlyList<ReportGraphEdgeDto>? Edges,
    /// <summary>برای ai_summary_stub همیشه disabled_stub.</summary>
    string? Status,
    string? Note,
    /// <summary>فقط برای chart: bar|line|pie — جدا از Note.</summary>
    string? ChartType = null,
    /// <summary>ستون‌های جدول با هدر فارسی از تعریف قالب.</summary>
    IReadOnlyList<ReportRenderColumnDto>? Columns = null);

public record ReportChartPointDto(string Label, double Value);

public record ReportGraphNodeDto(string Id, string Label);
public record ReportGraphEdgeDto(string From, string To, string? Label);

public record ReportRenderModelDto(
    Guid TemplateId,
    string TemplateCode,
    string TemplateTitle,
    Guid PatientId,
    IReadOnlyList<ReportRenderBlockDto> Blocks,
    IReadOnlyDictionary<string, JsonElement> DataSnapshot,
    IReadOnlyList<string> SkippedSources,
    DateTime ExecutedAtUtc);

public interface IReportExecutionService
{
    /// <param name="roles">نقش‌های JWT نشست؛ ACL منبع بر اساس همین لیست.</param>
    Task<ReportRenderModelDto> ExecuteAsync(
        Guid clinicId,
        ExecuteReportRequest request,
        string actor,
        IReadOnlyList<string> roles,
        CancellationToken ct = default);
}
