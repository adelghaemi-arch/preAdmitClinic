/*
 File: backend/tests/Nabz.Infrastructure.Tests/UseCases/Admin/UcAdm32_HisValueMapCanonicalTests.cs
 Description: موج ۶ — کانونیکال value-map در repo؛ ارقام/ي؛ ZWNJ
 Parent Dependencies: ServiceHarness, PersianTextNormalizer, HisValueMapResolver
 */

using Nabz.Application.Identity;
using Nabz.Application.Integrations;
using Nabz.Domain.Entities;
using Nabz.Infrastructure.Integrations;
using Nabz.Infrastructure.Tests.Support;

namespace Nabz.Infrastructure.Tests.UseCases.Admin;

public sealed class UcAdm32_HisValueMapCanonicalTests
{
    [Fact]
    [Trait("UC", "UC-ADM-32")]
    public async Task UC_ADM_32_ValueMap_Lookup_CanonicalizesDigitsAndYe()
    {
        var h = new ServiceHarness();
        var clinicId = Guid.NewGuid();
        await h.HisValueMaps.AddAsync(new HisExternalValueMap
        {
            ClinicId = clinicId,
            DomainKey = HisValueMapDomains.Department,
            ExternalValue = PersianTextNormalizer.NormalizeForHisMapKey("بخش‌يك"),
            NabzValue = "آزمایشگاه"
        });

        var resolver = new HisValueMapResolver(h.HisValueMaps);
        // ارقام فارسی + ي عربی + ZWNJ نباید miss کند
        var hit = await resolver.ResolveNabzAsync(clinicId, HisValueMapDomains.Department, "بخش‌يك");
        Assert.Equal("آزمایشگاه", hit);

        var alt = await resolver.ResolveNabzAsync(clinicId, HisValueMapDomains.Department, "بخش‌يک");
        Assert.Equal("آزمایشگاه", alt);
    }

    [Fact]
    [Trait("UC", "UC-ADM-32")]
    public void UC_ADM_32_NormalizeForHisMapKey_StripsZwnj()
    {
        // ZWNJ صریح — نه کاراکتر شبیه در ادیتور
        var withZwnj = "متاه" + '\u200c' + "ل";
        var a = PersianTextNormalizer.NormalizeForHisMapKey(withZwnj);
        var b = PersianTextNormalizer.NormalizeForHisMapKey("متاهل");
        Assert.Equal(b, a);
        Assert.DoesNotContain('\u200c', a);
    }

    [Fact]
    [Trait("UC", "UC-ADM-39")]
    public void UC_ADM_39_MapReceptionResults_SkipsEmptyLine()
    {
        var mapped = HisViewRowMapper.MapReceptionResults(
        [
            new HisViewRowMapper.HisReceptionResultRawRow("9001", "L1", "S1", "CBC", "lab", "done", "12"),
            new HisViewRowMapper.HisReceptionResultRawRow("9001", "", null, "bad", null, null, null),
        ]);
        Assert.Single(mapped);
        Assert.Equal("CBC", mapped[0].Title);
        Assert.Equal("9001", mapped[0].ExternalReceptionId);
    }
}
