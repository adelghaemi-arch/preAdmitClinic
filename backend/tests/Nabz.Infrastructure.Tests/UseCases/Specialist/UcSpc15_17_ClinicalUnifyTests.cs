/*
 File: backend/tests/Nabz.Infrastructure.Tests/UseCases/Specialist/UcSpc15_17_ClinicalUnifyTests.cs
 Description: UC-SPC-15/16 — خلاصه بالینی chart و بستن visit
 Parent Dependencies: ServiceHarness
 */

using Nabz.Application.Interfaces;
using Nabz.Domain.Enums;
using Nabz.Infrastructure.Tests.Support;

namespace Nabz.Infrastructure.Tests.UseCases.Specialist;

public sealed class UcSpc15_17_ClinicalUnifyTests
{
    [Fact]
    [Trait("UC", "UC-SPC-16")]
    public async Task UC_SPC_16_CloseVisit_SetsClosedAt_AndBlocksSave()
    {
        var h = new ServiceHarness();
        var clinicId = h.SeedClinic();
        var (patient, _) = h.SeedPatient(clinicId);
        var specialistId = Guid.NewGuid();
        var clinical = h.CreateClinicalFormService();
        var adminId = Guid.NewGuid();
        var created = await clinical.UpsertDefinitionAsync(
            clinicId, adminId, true, null, "close_f1", "فرم", null, "{}", null);
        await clinical.UpsertStructureAsync(created.Id, adminId, true,
            [new FormSectionUpsert(null, "S1", "ب", 1, null)],
            [new FormItemUpsert(null, "S1", "Q1", "س", "text", false, 1, null, null, null, "{}")]);
        await clinical.PublishAsync(created.Id, adminId, true);

        var visit = await clinical.EnsureOpenVisitAsync(clinicId, patient.Id, specialistId);
        var closed = await clinical.CloseVisitAsync(visit.Id, specialistId);
        Assert.NotNull(closed.ClosedAt);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            clinical.SaveResponseAsync(
                patient.Id, created.Id, visit.Id, specialistId, FormResponseStatus.Draft,
                [new FormAnswerInput("Q1", null, "x", null, false)]));
    }

    [Fact]
    [Trait("UC", "UC-SPC-16")]
    public async Task UC_SPC_16_EnsureOpen_AfterClose_CreatesNewVisit()
    {
        var h = new ServiceHarness();
        var clinicId = h.SeedClinic();
        var (patient, _) = h.SeedPatient(clinicId);
        var specialistId = Guid.NewGuid();
        var clinical = h.CreateClinicalFormService();
        var first = await clinical.EnsureOpenVisitAsync(clinicId, patient.Id, specialistId);
        await clinical.CloseVisitAsync(first.Id, specialistId);
        var second = await clinical.EnsureOpenVisitAsync(clinicId, patient.Id, specialistId);
        Assert.NotEqual(first.Id, second.Id);
        Assert.Null(second.ClosedAt);
    }

    [Fact]
    [Trait("UC", "UC-SPC-16")]
    public async Task UC_SPC_16_EnsureOpen_Twice_ReturnsSameOpenVisit()
    {
        var h = new ServiceHarness();
        var clinicId = h.SeedClinic();
        var (patient, _) = h.SeedPatient(clinicId);
        var specialistId = Guid.NewGuid();
        var clinical = h.CreateClinicalFormService();
        var first = await clinical.EnsureOpenVisitAsync(clinicId, patient.Id, specialistId);
        var second = await clinical.EnsureOpenVisitAsync(clinicId, patient.Id, specialistId);
        Assert.Equal(first.Id, second.Id);
        Assert.Null(second.ClosedAt);
    }

    [Fact]
    [Trait("UC", "UC-SPC-15")]
    public async Task UC_SPC_15_GetChart_IncludesOpenVisitClinicalSummaries()
    {
        var h = new ServiceHarness();
        var clinicId = h.SeedClinic();
        var (patient, _) = h.SeedPatient(clinicId);
        var specialistId = Guid.NewGuid();
        var clinical = h.CreateClinicalFormService();
        var adminId = Guid.NewGuid();
        var created = await clinical.UpsertDefinitionAsync(
            clinicId, adminId, true, null, "chart_f1", "فرم chart", null, "{}", null);
        await clinical.UpsertStructureAsync(created.Id, adminId, true,
            [
                new FormSectionUpsert(null, "VH_DEMO", "مشخصات مراجعه", 1, null),
                new FormSectionUpsert(null, "VH_HX", "سوابق پزشکی", 2, null),
            ],
            [
                new FormItemUpsert(null, "VH_DEMO", "VH_fullName", "نام و نام خانوادگی", "text", false, 1, null, null, null,
                    """{"conceptKind":"demographics","aiTags":["fullName"]}"""),
                new FormItemUpsert(null, "VH_HX", "Q1", "سابقه دیابت", "yn_unk", false, 1, null, null, null,
                    """{"redFlagOnYes":true}"""),
                new FormItemUpsert(null, "VH_HX", "Q2", "سابقه آسم", "yn_unk", false, 2, null, null, null, "{}"),
            ]);
        await clinical.PublishAsync(created.Id, adminId, true);
        var visit = await clinical.EnsureOpenVisitAsync(clinicId, patient.Id, specialistId);
        await clinical.SaveResponseAsync(
            patient.Id, created.Id, visit.Id, specialistId, FormResponseStatus.Draft,
            [
                new FormAnswerInput("VH_fullName", null, "علی تست", null, false),
                new FormAnswerInput("Q1", "yes", "yes", "تحت درمان", false),
            ]);

        var svc = h.CreatePatientService();
        var chart = await svc.GetChartAsync(patient.Id);
        Assert.NotNull(chart);
        Assert.Equal(visit.Id, chart!.OpenClinicalVisitId);
        // خلاصه بالینی از endpoint جدا (lazy) می‌آید
        var summaries = await svc.GetClinicalChartSummariesAsync(patient.Id);
        var row = Assert.Single(summaries, s => s.FormId == created.Id);
        // دموگرافیک در مخرج نیست؛ فقط ۲ آیتم تخصصی
        Assert.Equal(1, row.FilledCount);
        Assert.Equal(2, row.ItemCount);
        Assert.DoesNotContain(row.FilledSections.SelectMany(s => s.Answers), a => a.ItemCode == "VH_fullName");
        var q1 = Assert.Single(row.FilledSections.SelectMany(s => s.Answers), a => a.ItemCode == "Q1");
        Assert.True(q1.IsRedFlag);
        Assert.True(q1.IsSpecial);
        Assert.True(q1.HasNotes);
    }

    [Fact]
    [Trait("UC", "UC-SPC-15")]
    public async Task UC_SPC_15_SelectAffirmativeHistory_IsSpecial_NotNegative()
    {
        var h = new ServiceHarness();
        var clinicId = h.SeedClinic();
        var (patient, _) = h.SeedPatient(clinicId);
        var specialistId = Guid.NewGuid();
        var clinical = h.CreateClinicalFormService();
        var adminId = Guid.NewGuid();
        var created = await clinical.UpsertDefinitionAsync(
            clinicId, adminId, true, null, "chart_hx_sel", "سوابق", null, "{}", null);
        await clinical.UpsertStructureAsync(created.Id, adminId, true,
            [new FormSectionUpsert(null, "VH_HX", "سوابق پزشکی و جراحی", 1, null)],
            [
                new FormItemUpsert(null, "VH_HX", "VH_hx_flag", "سابقه بیماری", "select", false, 1, null,
                    null, null, "{}"),
                new FormItemUpsert(null, "VH_HX", "VH_adm_flag", "سابقه بستری", "select", false, 2, null,
                    null, null, "{}"),
                new FormItemUpsert(null, "VH_HX", "VH_med_flag", "داروهای فعلی", "select", false, 3, null,
                    null, null, "{}"),
            ]);
        await clinical.PublishAsync(created.Id, adminId, true);
        var visit = await clinical.EnsureOpenVisitAsync(clinicId, patient.Id, specialistId);
        await clinical.SaveResponseAsync(
            patient.Id, created.Id, visit.Id, specialistId, FormResponseStatus.Draft,
            [
                new FormAnswerInput("VH_hx_flag", null, "سابقه دارد", null, false),
                new FormAnswerInput("VH_adm_flag", null, "سابقه ندارد", null, false),
                new FormAnswerInput("VH_med_flag", null, "مصرف ندارد", null, false),
            ]);

        var summaries = await h.CreatePatientService().GetClinicalChartSummariesAsync(patient.Id);
        var row = Assert.Single(summaries, s => s.FormId == created.Id);
        var answers = row.FilledSections.SelectMany(s => s.Answers).ToList();
        Assert.Equal(3, answers.Count);
        Assert.True(Assert.Single(answers, a => a.ItemCode == "VH_hx_flag").IsSpecial);
        Assert.False(Assert.Single(answers, a => a.ItemCode == "VH_adm_flag").IsSpecial);
        Assert.False(Assert.Single(answers, a => a.ItemCode == "VH_med_flag").IsSpecial);
    }
}
