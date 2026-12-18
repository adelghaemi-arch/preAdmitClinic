/*
 File: backend/src/Nabz.Infrastructure/Reports/DeterministicReportBinder.cs
 Description: بایندر قطعی بلوک‌های قالب گزارش به دادهٔ واکشی‌شده
 Parent Dependencies: ReportTemplateDefinition
 */

using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Nabz.Application.Interfaces;
using Nabz.Application.Reports;

namespace Nabz.Infrastructure.Reports;

public static class DeterministicReportBinder
{
    private static readonly Regex Placeholder = new(@"\{\{\s*([a-zA-Z0-9_.]+)\s*\}\}", RegexOptions.Compiled);

    public static IReadOnlyList<ReportRenderBlockDto> Bind(
        ReportTemplateDefinitionDoc definition,
        IReadOnlyDictionary<string, JsonElement> dataByKey)
    {
        var blocks = new List<ReportRenderBlockDto>(definition.Blocks.Count);
        foreach (var b in definition.Blocks)
        {
            blocks.Add(b.Type switch
            {
                ReportBlockTypes.TextTemplate => BindText(b, dataByKey),
                ReportBlockTypes.Table => BindTable(b, dataByKey),
                ReportBlockTypes.Chart => BindChart(b, dataByKey),
                ReportBlockTypes.Graph => BindGraph(b, dataByKey),
                ReportBlockTypes.AiSummaryStub => BindAiStub(b),
                _ => new ReportRenderBlockDto(b.Id, b.Type, b.Title, null, null, null, null, null, "unsupported", "نوع بلوک پشتیبانی نمی‌شود.")
            });
        }
        return blocks;
    }

    private static ReportRenderBlockDto BindAiStub(ReportBlockDef b)
        => new(
            b.Id,
            ReportBlockTypes.AiSummaryStub,
            b.Title,
            b.Label ?? "خلاصهٔ هوشمند (غیرفعال — غیرقطعی)",
            null, null, null, null,
            "disabled_stub",
            "این بخش اختیاری و غیرقطعی است؛ در v1 بدون LLM و بدون ارسال PII اجرا نمی‌شود.");

    private static ReportRenderBlockDto BindText(ReportBlockDef b, IReadOnlyDictionary<string, JsonElement> data)
    {
        var template = b.Template ?? string.Empty;
        var text = Placeholder.Replace(template, m =>
        {
            var path = m.Groups[1].Value;
            return TryResolveString(data, path) ?? string.Empty;
        });
        return new ReportRenderBlockDto(b.Id, b.Type, b.Title, text, null, null, null, null, null, null);
    }

    private static ReportRenderBlockDto BindTable(ReportBlockDef b, IReadOnlyDictionary<string, JsonElement> data)
    {
        var rows = new List<IReadOnlyDictionary<string, string>>();
        var cols = b.Columns ?? [];
        if (!string.IsNullOrWhiteSpace(b.Binding) && TryResolve(data, b.Binding!, out var el) && el.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in el.EnumerateArray())
            {
                var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var c in cols)
                {
                    row[c.Key] = item.ValueKind == JsonValueKind.Object && item.TryGetProperty(c.Key, out var cell)
                        ? CellToString(cell)
                        : string.Empty;
                }
                rows.Add(row);
            }
        }
        // هدر فارسی از تعریف قالب — FE دیگر Object.keys خام نشان ندهد
        var columnDtos = cols
            .Select(c => new ReportRenderColumnDto(c.Key, string.IsNullOrWhiteSpace(c.Header) ? c.Key : c.Header))
            .ToList();
        return new ReportRenderBlockDto(b.Id, b.Type, b.Title, null, rows, null, null, null, null, null, null, columnDtos);
    }

    private static ReportRenderBlockDto BindChart(ReportBlockDef b, IReadOnlyDictionary<string, JsonElement> data)
    {
        var series = new List<ReportChartPointDto>();
        var path = b.SeriesBinding ?? b.Binding;
        if (!string.IsNullOrWhiteSpace(path) && TryResolve(data, path!, out var el) && el.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in el.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;
                var label = item.TryGetProperty("label", out var l) ? CellToString(l) : "?";
                var value = item.TryGetProperty("value", out var v) && v.TryGetDouble(out var d) ? d : 0;
                series.Add(new ReportChartPointDto(label, value));
            }
        }
        return new ReportRenderBlockDto(b.Id, b.Type, b.Title, null, null, series, null, null, null, null, b.ChartType);
    }

    private static ReportRenderBlockDto BindGraph(ReportBlockDef b, IReadOnlyDictionary<string, JsonElement> data)
    {
        var nodes = new List<ReportGraphNodeDto>();
        var edges = new List<ReportGraphEdgeDto>();
        if (!string.IsNullOrWhiteSpace(b.NodesBinding) && TryResolve(data, b.NodesBinding!, out var nEl) && nEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in nEl.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;
                var id = item.TryGetProperty("id", out var idEl) ? CellToString(idEl) : Guid.NewGuid().ToString("N");
                var label = item.TryGetProperty("label", out var lb) ? CellToString(lb) : id;
                nodes.Add(new ReportGraphNodeDto(id, label));
            }
        }
        if (!string.IsNullOrWhiteSpace(b.EdgesBinding) && TryResolve(data, b.EdgesBinding!, out var eEl) && eEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in eEl.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;
                var from = item.TryGetProperty("from", out var f) ? CellToString(f) : "";
                var to = item.TryGetProperty("to", out var t) ? CellToString(t) : "";
                var label = item.TryGetProperty("label", out var lb) ? CellToString(lb) : null;
                if (!string.IsNullOrEmpty(from) && !string.IsNullOrEmpty(to))
                    edges.Add(new ReportGraphEdgeDto(from, to, label));
            }
        }
        return new ReportRenderBlockDto(b.Id, b.Type, b.Title, null, null, null, nodes, edges, null, null);
    }

    internal static string? TryResolveString(IReadOnlyDictionary<string, JsonElement> data, string path)
        => TryResolve(data, path, out var el) ? CellToString(el) : null;

    internal static bool TryResolve(IReadOnlyDictionary<string, JsonElement> data, string path, out JsonElement el)
    {
        el = default;
        var parts = path.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0) return false;
        if (!data.TryGetValue(parts[0], out var cur)) return false;
        for (var i = 1; i < parts.Length; i++)
        {
            if (cur.ValueKind != JsonValueKind.Object || !cur.TryGetProperty(parts[i], out var next))
                return false;
            cur = next;
        }
        el = cur;
        return true;
    }

    private static string CellToString(JsonElement el) => el.ValueKind switch
    {
        JsonValueKind.String => el.GetString() ?? string.Empty,
        JsonValueKind.Number => el.TryGetInt64(out var l) ? l.ToString(CultureInfo.InvariantCulture) : el.GetDouble().ToString(CultureInfo.InvariantCulture),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        JsonValueKind.Null => string.Empty,
        _ => el.GetRawText()
    };
}
