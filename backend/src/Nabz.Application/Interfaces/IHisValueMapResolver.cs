/*
 File: backend/src/Nabz.Application/Interfaces/IHisValueMapResolver.cs
 Description: resolve عمومی مقدار خام HIS از جدول مپینگ (+ مترادف داخلی)
 Parent Dependencies: HisValueMapDomains
 */

namespace Nabz.Application.Interfaces;

/// <summary>
/// برای هر DomainKey (جنسیت، تاهل، رده، واحد، …): اول جدول مپینگ کلینیک،
/// بعد مترادف شناخته‌شدهٔ نبض با یادگیری خودکار در مپینگ.
/// </summary>
public interface IHisValueMapResolver
{
    /// <summary>کد نبض اگر مپ/مترادف شناخته شد؛ وگرنه null (خام در staging می‌ماند).</summary>
    Task<string?> ResolveNabzAsync(Guid clinicId, string domainKey, string? rawExternalValue, CancellationToken ct = default);
}
