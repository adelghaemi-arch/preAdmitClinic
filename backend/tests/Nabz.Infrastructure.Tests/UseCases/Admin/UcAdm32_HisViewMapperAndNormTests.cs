/*
 File: backend/tests/Nabz.Infrastructure.Tests/UseCases/Admin/UcAdm32_HisViewMapperAndNormTests.cs
 Description: UC-ADM-32/33/36 — mapper ویو HIS + نرمال اسکریپت + ReceptionDate شمسی
 Parent Dependencies: HisViewRowMapper, PersianTextNormalizer, ShamsiCalendarDate, HisValueMapResolver
 */

using System.Globalization;
using Nabz.Application.Identity;
using Nabz.Application.Integrations;
using Nabz.Domain.Entities;
using Nabz.Infrastructure.Integrations;
using Nabz.Infrastructure.Tests.Support;

namespace Nabz.Infrastructure.Tests.UseCases.Admin;

public sealed class UcAdm32_HisViewMapperAndNormTests
{
    [Fact]
    public void UC_ADM_32_MapInsurance_UsesCodeAsExternalId_AndInvertsDisabled()
    {
        var row = HisViewRowMapper.MapInsurance("170", "بانك توسعه", isDisabled: false);
        Assert.NotNull(row);
        Assert.Equal("170", row!.ExternalId);
        Assert.Equal("170", row.Code);
        Assert.True(row.IsActive);

        var inactive = HisViewRowMapper.MapInsurance("176", "قدیمی", isDisabled: true);
        Assert.False(inactive!.IsActive);
    }

    [Fact]
    public void UC_ADM_33_Dedupe_KeepsMaxReceptionId_AndCompositeExternalId()
    {
        var rows = new[]
        {
            new HisReceptionRawRow(10, "170", false, "علی", "رضایی", "0499370899", "09120000001",
                Sex: true, "1368/01/01", new DateTime(1989, 3, 21), "پدر", null),
            new HisReceptionRawRow(99, "170", false, "علی", "رضایی", "0499370899", "09121111111",
                Sex: true, "1368/01/01", new DateTime(1989, 3, 21), "پدر", "1403/10/26"),
            new HisReceptionRawRow(50, "170", true, "علی", "رضایی", "0499370899", null,
                Sex: true, null, null, null, null),
            // کدملی با ارقام فارسی → پس از نرمال همان 0011223340 معتبر تست‌ها
            new HisReceptionRawRow(5, "170", false, "سارا", "احمدی", "۰۰۱۱۲۲۳۳۴۰", null,
                Sex: false, null, null, null, null),
            new HisReceptionRawRow(1, "170", false, "بدون", "کدملی", "0", null,
                Sex: null, null, null, null, null),
        };

        var patients = HisViewRowMapper.DedupePatientsByNationalId("170", rows);
        Assert.Equal(2, patients.Count);

        var ali = patients.Single(p => p.NationalId == "0499370899");
        Assert.Equal("170:0499370899", ali.ExternalId);
        Assert.Equal("09121111111", ali.Phone);
        Assert.Equal("1", ali.GenderRaw);

        var sara = patients.Single(p => p.NationalId == "0011223340");
        Assert.Equal("0", sara.GenderRaw);
        Assert.Equal("170:0011223340", sara.ExternalId);
    }

    [Fact]
    [Trait("UC", "UC-ADM-36")]
    public void UC_ADM_36_MapReceptions_ParsesJalaliReceptionDate()
    {
        var rows = new[]
        {
            new HisReceptionRawRow(318791, "170", false, "علی", "رضایی", "0499370899", null,
                Sex: true, null, null, null, "1405/09/24"),
            new HisReceptionRawRow(1, "170", false, "بی", "تاریخ", "0079028748", null,
                Sex: false, null, null, null, ""),
            new HisReceptionRawRow(2, "170", false, "بد", "فرمت", "0011223340", null,
                Sex: null, null, null, null, "not-a-date"),
        };

        var mapped = HisViewRowMapper.MapReceptions(rows);
        Assert.Equal(3, mapped.Count);

        Assert.True(ShamsiCalendarDate.TryParseCalendarDate("1405/09/24", out var expected));
        Assert.Equal(expected, mapped[0].ReceptionDate);
        Assert.Null(mapped[1].ReceptionDate);
        Assert.Null(mapped[2].ReceptionDate);
    }

    [Fact]
    [Trait("UC", "UC-ADM-36")]
    public void UC_ADM_36_ShamsiCalendarDate_RoundTripFilterString()
    {
        Assert.True(ShamsiCalendarDate.TryParseCalendarDate("1405/09/24", out var g));
        Assert.Equal("1405/09/24", ShamsiCalendarDate.ToJalaliYmd(g));

        // ارقام فارسی خام ویو هم باید پارس شوند
        Assert.True(ShamsiCalendarDate.TryParseCalendarDate("۱۴۰۵/۰۹/۲۴", out var gFa));
        Assert.Equal(g, gFa);

        var today = DateOnly.ParseExact("2026-12-16", "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var ymd = ShamsiCalendarDate.ToJalaliYmd(today);
        Assert.Matches(@"^\d{4}/\d{2}/\d{2}$", ymd);
        Assert.True(ShamsiCalendarDate.TryParseCalendarDate(ymd, out var back));
        Assert.Equal(today, back);
    }

    [Fact]
    public void PersianTextNormalizer_UnifiesDigitsAndArabicLetters()
    {
        Assert.Equal("012", PersianTextNormalizer.NormalizeForHisMapKey("۰۱۲"));
        Assert.Equal("012", PersianTextNormalizer.NormalizeForHisMapKey("٠١٢"));
        Assert.Equal("کتاب", PersianTextNormalizer.NormalizePersianLetters("كتاب"));
        Assert.Equal("ی", PersianTextNormalizer.NormalizePersianLetters("ي"));
    }

    [Fact]
    public async Task UC_ADM_33_HisValueMap_Gender0AndArabicYeh_ResolveSame()
    {
        var h = new ServiceHarness();
        var clinicId = Guid.NewGuid();
        h.Store.Clinics.Add(new Clinic { Id = clinicId, Name = "ک" });
        var resolver = new HisValueMapResolver(h.HisValueMaps);

        Assert.Equal("زن", await resolver.ResolveNabzAsync(clinicId, HisValueMapDomains.Gender, "0"));
        Assert.Equal("مرد", await resolver.ResolveNabzAsync(clinicId, HisValueMapDomains.Gender, "1"));
        Assert.Equal("زن", await resolver.ResolveNabzAsync(clinicId, HisValueMapDomains.Gender, "۰"));

        // ك عربی در مقدار خام نباید کلید جدا بسازد
        Assert.Equal("متأهل", await resolver.ResolveNabzAsync(clinicId, HisValueMapDomains.MaritalStatus, "متأهل"));
    }
}
