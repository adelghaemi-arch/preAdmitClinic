/*
 File: backend/src/Nabz.Application/Reports/ReportTemplateDefinition.cs
 Description: قرارداد اسکیمای قالب گزارش EMR و اعتبارسنجی قطعی
 Parent Dependencies: none
 */

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Nabz.Application.Reports;

public static class ApprovedReportDataSourceIds
{
    public const string PatientProfile = "patient.profile";
    public const string PatientFormResponses = "patient.form_responses";
    public const string PatientDocumentsMeta = "patient.documents_meta";
    public const string PatientIntakeFlags = "patient.intake_flags";
    /// <summary>پاسخ‌های FormKind.Clinical روی یک ClinicalVisit — جدا از پیش‌پذیرش.</summary>
    public const string PatientClinicalFormResponses = "patient.clinical_form_responses";
    /// <summary>متای سبک visit باز (بدون answers کامل).</summary>
    public const string PatientOpenVisitMeta = "patient.open_visit_meta";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        PatientProfile,
        PatientFormResponses,
        PatientDocumentsMeta,
        PatientIntakeFlags,
        PatientClinicalFormResponses,
        PatientOpenVisitMeta
    };
}

public static class ReportBlockTypes
{
    public const string TextTemplate = "text_template";
    public const string Table = "table";
    public const string Chart = "chart";
    public const string Graph = "graph";
    public const string AiSummaryStub = "ai_summary_stub";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        TextTemplate, Table, Chart, Graph, AiSummaryStub
    };
}

public sealed class ReportTemplateDefinitionDoc
{
    [JsonPropertyName("version")]
    public int Version { get; set; } = 1;

    [JsonPropertyName("parameters")]
    public List<ReportParameterDef> Parameters { get; set; } = [];

    [JsonPropertyName("dataSources")]
    public List<ReportDataSourceRef> DataSources { get; set; } = [];

    [JsonPropertyName("blocks")]
    public List<ReportBlockDef> Blocks { get; set; } = [];
}

public sealed class ReportParameterDef
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("type")]
    public string Type { get; set; } = "string";

    [JsonPropertyName("required")]
    public bool Required { get; set; }
}

public sealed class ReportDataSourceRef
{
    [JsonPropertyName("key")]
    public string Key { get; set; } = string.Empty;

    [JsonPropertyName("sourceId")]
    public string SourceId { get; set; } = string.Empty;
}

public sealed class ReportBlockDef
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;

    [JsonPropertyName("title")]
    public string? Title { get; set; }

    /// <summary>متن قالب برای text_template — جای‌گذاری {{path}}.</summary>
    [JsonPropertyName("template")]
    public string? Template { get; set; }

    [JsonPropertyName("binding")]
    public string? Binding { get; set; }

    [JsonPropertyName("columns")]
    public List<ReportTableColumnDef>? Columns { get; set; }

    [JsonPropertyName("chartType")]
    public string? ChartType { get; set; }

    [JsonPropertyName("seriesBinding")]
    public string? SeriesBinding { get; set; }

    [JsonPropertyName("nodesBinding")]
    public string? NodesBinding { get; set; }

    [JsonPropertyName("edgesBinding")]
    public string? EdgesBinding { get; set; }

    [JsonPropertyName("label")]
    public string? Label { get; set; }

    /// <summary>فقط برای ai_summary_stub؛ در v1 همیشه deny.</summary>
    [JsonPropertyName("piiPolicy")]
    public string? PiiPolicy { get; set; }
}

public sealed class ReportTableColumnDef
{
    [JsonPropertyName("key")]
    public string Key { get; set; } = string.Empty;

    [JsonPropertyName("header")]
    public string Header { get; set; } = string.Empty;
}

public static class ReportTemplateDefinitionValidator
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static ReportTemplateDefinitionDoc ParseAndValidate(string? definitionJson)
    {
        if (string.IsNullOrWhiteSpace(definitionJson))
            throw new InvalidOperationException("DefinitionJson خالی است.");

        ReportTemplateDefinitionDoc doc;
        try
        {
            doc = JsonSerializer.Deserialize<ReportTemplateDefinitionDoc>(definitionJson, JsonOpts)
                ?? throw new InvalidOperationException("DefinitionJson نامعتبر است.");
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException("DefinitionJson قابل‌پارس نیست: " + ex.Message);
        }

        if (doc.Version < 1)
            throw new InvalidOperationException("version قالب باید ≥ ۱ باشد.");

        if (doc.Blocks.Count == 0)
            throw new InvalidOperationException("حداقل یک بلوک لازم است.");

        var paramNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in doc.Parameters)
        {
            var name = (p.Name ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(name))
                throw new InvalidOperationException("نام پارامتر خالی است.");
            if (!paramNames.Add(name))
                throw new InvalidOperationException($"پارامتر تکراری: {name}");
            p.Name = name;
        }

        // patientId همیشه پارامتر منطقی اجراست؛ اگر در schema نبود اضافه می‌شود
        if (!paramNames.Contains("patientId"))
        {
            doc.Parameters.Insert(0, new ReportParameterDef { Name = "patientId", Type = "guid", Required = true });
        }

        var sourceKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var ds in doc.DataSources)
        {
            var key = (ds.Key ?? string.Empty).Trim();
            var sourceId = (ds.SourceId ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(sourceId))
                throw new InvalidOperationException("dataSource.key و sourceId الزامی‌اند.");
            if (!ApprovedReportDataSourceIds.All.Contains(sourceId))
                throw new InvalidOperationException($"منبع دادهٔ غیرمجاز: {sourceId}");
            if (!sourceKeys.Add(key))
                throw new InvalidOperationException($"کلید منبع تکراری: {key}");
            ds.Key = key;
            ds.SourceId = sourceId;
        }

        var blockIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var b in doc.Blocks)
        {
            var id = (b.Id ?? string.Empty).Trim();
            var type = (b.Type ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(id))
                throw new InvalidOperationException("شناسهٔ بلوک خالی است.");
            if (!blockIds.Add(id))
                throw new InvalidOperationException($"بلوک تکراری: {id}");
            if (!ReportBlockTypes.All.Contains(type))
                throw new InvalidOperationException($"نوع بلوک غیرمجاز: {type}");
            b.Id = id;
            b.Type = type.ToLowerInvariant();

            if (b.Type == ReportBlockTypes.TextTemplate && string.IsNullOrWhiteSpace(b.Template))
                throw new InvalidOperationException($"بلوک متن {id}: template الزامی است.");
            if (b.Type == ReportBlockTypes.Table && (b.Columns is null || b.Columns.Count == 0))
                throw new InvalidOperationException($"بلوک جدول {id}: columns الزامی است.");
            if (b.Type == ReportBlockTypes.Chart)
            {
                var ct = (b.ChartType ?? "bar").Trim().ToLowerInvariant();
                if (ct is not ("bar" or "line" or "pie"))
                    throw new InvalidOperationException($"بلوک نمودار {id}: chartType باید bar|line|pie باشد.");
                b.ChartType = ct;
            }
            if (b.Type == ReportBlockTypes.AiSummaryStub)
            {
                // خلاصهٔ هوشمند در v1 فقط stub؛ PII ارسال نمی‌شود
                b.PiiPolicy = "deny";
                if (string.IsNullOrWhiteSpace(b.Label))
                    b.Label = "خلاصهٔ هوشمند (غیرفعال — غیرقطعی)";
            }
        }

        return doc;
    }

    public static string Serialize(ReportTemplateDefinitionDoc doc)
        => JsonSerializer.Serialize(doc, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        });
}
