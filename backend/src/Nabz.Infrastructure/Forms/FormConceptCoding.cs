/*
 File: backend/src/Nabz.Infrastructure/Forms/FormConceptCoding.cs
 Description: استخراج ConceptKey از CodingJson برای hydrate بین‌فرمی بالینی
 Parent Dependencies: FormItem.CodingJson
 */

using System.Text.Json;

namespace Nabz.Infrastructure.Forms;

public readonly record struct FormConceptRef(string System, string ConceptKey);

public static class FormConceptCoding
{
    private static readonly string[] PrioritySystems = ["umls", "snomed", "loinc", "icd10"];

    /// <summary>
    /// اولویت umls→snomed→loinc→icd10؛ در نبود کد استاندارد، ItemCode با system=item.
    /// </summary>
    public static FormConceptRef Resolve(string itemCode, string? codingJson)
    {
        if (!string.IsNullOrWhiteSpace(codingJson) && codingJson != "{}")
        {
            try
            {
                using var doc = JsonDocument.Parse(codingJson);
                var root = doc.RootElement;
                foreach (var system in PrioritySystems)
                {
                    if (!root.TryGetProperty(system, out var node)) continue;
                    var key = ExtractCode(node);
                    if (!string.IsNullOrWhiteSpace(key))
                        return new FormConceptRef(system, key.Trim());
                }
            }
            catch (JsonException)
            {
                // JSON خراب — fallback به ItemCode
            }
        }

        return new FormConceptRef("item", itemCode);
    }

    private static string? ExtractCode(JsonElement node)
    {
        if (node.ValueKind == JsonValueKind.String)
            return node.GetString();
        // seed پیش‌پذیرش/ویزیت: "umls": ["C…"] — اولین کد معتبر
        if (node.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in node.EnumerateArray())
            {
                var nested = ExtractCode(el);
                if (!string.IsNullOrWhiteSpace(nested))
                    return nested;
            }
            return null;
        }
        if (node.ValueKind == JsonValueKind.Object)
        {
            if (node.TryGetProperty("code", out var code) && code.ValueKind == JsonValueKind.String)
                return code.GetString();
            if (node.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String)
                return id.GetString();
        }
        return null;
    }
}
