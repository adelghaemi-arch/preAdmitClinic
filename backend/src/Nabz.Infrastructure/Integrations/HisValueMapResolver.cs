/*
 File: backend/src/Nabz.Infrastructure/Integrations/HisValueMapResolver.cs
 Description: مپینگ عمومی HIS — gender / marital_status / job_category / department
 Parent Dependencies: IHisExternalValueMapRepository, MaritalStatusNormalizer
 */

using Nabz.Application.Identity;
using Nabz.Application.Integrations;
using Nabz.Application.Interfaces;
using Nabz.Application.Interfaces.Repositories;
using Nabz.Domain.Entities;

namespace Nabz.Infrastructure.Integrations;

public sealed class HisValueMapResolver(IHisExternalValueMapRepository maps) : IHisValueMapResolver
{
    public async Task<string?> ResolveNabzAsync(
        Guid clinicId, string domainKey, string? rawExternalValue, CancellationToken ct = default)
    {
        var trimmed = (rawExternalValue ?? "").Trim();
        if (trimmed.Length == 0) return null;

        var key = domainKey.Trim().ToLowerInvariant();
        var mapped = await maps.FindAsync(clinicId, key, trimmed, ct);
        if (mapped is not null && !string.IsNullOrWhiteSpace(mapped.NabzValue))
            return mapped.NabzValue.Trim();

        var synonym = TryBuiltinSynonym(key, trimmed);
        if (synonym is null) return null;

        // یادگیری خودکار مترادف شناخته‌شده برای دفعات بعد
        if (mapped is null)
        {
            await maps.AddAsync(new HisExternalValueMap
            {
                ClinicId = clinicId,
                DomainKey = key,
                ExternalValue = trimmed,
                NabzValue = synonym
            }, ct);
        }

        return synonym;
    }

    private static string? TryBuiltinSynonym(string domainKey, string raw)
    {
        if (domainKey == HisValueMapDomains.Gender)
        {
            var g = NormalizeGender(raw);
            return g is "مرد" or "زن" ? g : null;
        }

        if (domainKey == HisValueMapDomains.MaritalStatus)
            return MaritalStatusNormalizer.Normalize(raw);

        if (domainKey == HisValueMapDomains.JobCategory)
            return MatchJobCategory(raw);

        // واحد سازمانی کاتالوگ ثابت ندارد — فقط از جدول مپینگ
        return null;
    }

    private static string NormalizeGender(string raw)
    {
        var g = raw.Trim();
        if (g.Contains("زن", StringComparison.Ordinal) || g.Contains("مونث", StringComparison.Ordinal)
            || g.Contains("خانم", StringComparison.Ordinal) || g.Equals("f", StringComparison.OrdinalIgnoreCase)
            || g.Equals("female", StringComparison.OrdinalIgnoreCase) || g == "2")
            return "زن";
        if (g.Contains("مرد", StringComparison.Ordinal) || g.Contains("مذكر", StringComparison.Ordinal)
            || g.Contains("مذکر", StringComparison.Ordinal) || g.Contains("آقا", StringComparison.Ordinal)
            || g.Equals("m", StringComparison.OrdinalIgnoreCase)
            || g.Equals("male", StringComparison.OrdinalIgnoreCase) || g == "1")
            return "مرد";
        return g;
    }

    private static string? MatchJobCategory(string raw)
    {
        var t = raw.Trim();
        foreach (var c in NabzJobCategories.Canonical)
        {
            if (string.Equals(c, t, StringComparison.OrdinalIgnoreCase)) return c;
            if (c.Contains(t, StringComparison.OrdinalIgnoreCase) || t.Contains(c, StringComparison.OrdinalIgnoreCase))
                return c;
        }
        return null;
    }
}
