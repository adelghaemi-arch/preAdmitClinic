/*
 File: backend/tests/Nabz.Infrastructure.Tests/UseCases/Specialist/UcSpc19_20_OverrideAndSpecialtyTests.cs
 Description: UC-SPC-19 override مخاطب مخفی + UC-SPC-20 رتبه‌بندی نرم تخصص در صف
 Parent Dependencies: ClinicalFormService, ServiceHarness
 */

using Nabz.Application.Interfaces;
using Nabz.Domain.Enums;
using Nabz.Infrastructure.Services;
using Nabz.Infrastructure.Tests.Support;

namespace Nabz.Infrastructure.Tests.UseCases.Specialist;

public sealed class UcSpc19_20_OverrideAndSpecialtyTests
{
    [Fact]
    [Trait("UC", "UC-SPC-19")]
    public async Task UC_SPC_19_IncludeAudienceHidden_ExpandsHydrateVisibleCodes()
    {
        var h = new ServiceHarness();
        var clinicId = h.SeedClinic();
        var (patient, _) = h.SeedPatient(clinicId);
        patient.Person.Gender = "مرد";
        var specialistId = Guid.NewGuid();
        var svc = h.CreateClinicalFormService();

        var form = await svc.UpsertDefinitionAsync(
            clinicId, specialistId, true, null, "visit_override_t", "تست override", null, "{}", 1);
        await svc.UpsertStructureAsync(form.Id, specialistId, true,
            [
                new FormSectionUpsert(null, "VIT", "حیاتی", 1, null),
                new FormSectionUpsert(null, "GYN", "زنان", 2, null)
            ],
            [
                new FormItemUpsert(null, "VIT", "BP", "فشار", "number", false, 1, "[]", null, null,
                    """{"loinc":["8480-6"],"umls":["C0871470"]}"""),
                new FormItemUpsert(null, "GYN", "GYN_EXAM", "معاینه زنان", "yn_unk", false, 2,
                    """[{"field":"gender","op":"eq","value":"زن"}]""", null, null,
                    """{"snomed":["5880005"],"umls":["C0031809"]}""")
            ]);
        await svc.PublishAsync(form.Id, specialistId, true);

        var visit = await svc.EnsureOpenVisitAsync(clinicId, patient.Id, specialistId);
        var closed = await svc.HydrateAsync(form.Id, patient.Id, visit.Id, specialistId);
        Assert.DoesNotContain(closed.VisibleItemCodes, c => c == "GYN_EXAM");
        Assert.False(closed.IncludeAudienceHidden);

        await svc.SaveResponseAsync(
            patient.Id, form.Id, visit.Id, specialistId, FormResponseStatus.Draft,
            [new FormAnswerInput("BP", null, "120", null, false)],
            includeAudienceHidden: true);

        var opened = await svc.HydrateAsync(form.Id, patient.Id, visit.Id, specialistId);
        Assert.True(opened.IncludeAudienceHidden);
        Assert.Contains(opened.VisibleItemCodes, c => c == "GYN_EXAM");
    }

    [Fact]
    [Trait("UC", "UC-SPC-20")]
    public async Task UC_SPC_20_Queue_RanksSpecialtyMatchAfterAudience()
    {
        var h = new ServiceHarness();
        var clinicId = h.SeedClinic();
        var (patient, _) = h.SeedPatient(clinicId);
        patient.Person.Gender = "مرد";
        var specialistId = Guid.NewGuid();
        h.Store.Users.Add(new Nabz.Domain.Entities.User
        {
            Id = specialistId,
            PersonId = Guid.NewGuid(),
            SpecialtyCode = "cardio",
            IsActive = true
        });

        var svc = h.CreateClinicalFormService();
        var health = await svc.UpsertDefinitionAsync(
            clinicId, specialistId, true, null, "visit_health_q", "سلامت عمومی", null, "{}", 10,
            specialtyTagsJson: """["gp"]""");
        var ecg = await svc.UpsertDefinitionAsync(
            clinicId, specialistId, true, null, "visit_ecg_q", "نوار قلب", null, "{}", 20,
            specialtyTagsJson: """["cardio"]""");
        await svc.UpsertStructureAsync(health.Id, specialistId, true,
            [new FormSectionUpsert(null, "S", "س", 1, null)],
            [new FormItemUpsert(null, "S", "A", "آ", "text", false, 1, "[]", null, null, "{}")]);
        await svc.UpsertStructureAsync(ecg.Id, specialistId, true,
            [new FormSectionUpsert(null, "S", "س", 1, null)],
            [new FormItemUpsert(null, "S", "B", "ب", "text", false, 1, "[]", null, null, "{}")]);
        await svc.PublishAsync(health.Id, specialistId, true);
        await svc.PublishAsync(ecg.Id, specialistId, true);

        var visit = await svc.EnsureOpenVisitAsync(clinicId, patient.Id, specialistId);
        var queue = await svc.GetFormQueueAsync(clinicId, patient.Id, specialistId, visit.Id);

        Assert.Contains(queue, q => q.Code == "visit_ecg_q" && q.SpecialtyMatch);
        Assert.Contains(queue, q => q.Code == "visit_health_q" && !q.SpecialtyMatch);
        var ecgRank = queue.First(q => q.Code == "visit_ecg_q").PriorityRank;
        var healthRank = queue.First(q => q.Code == "visit_health_q").PriorityRank;
        Assert.True(ecgRank < healthRank);
    }

    [Fact]
    [Trait("UC", "UC-SPC-20")]
    public void MatchesSpecialty_EmptyTags_IsUniversal()
    {
        Assert.True(ClinicalFormService.MatchesSpecialty("cardio", null));
        Assert.True(ClinicalFormService.MatchesSpecialty("cardio", "[]"));
        Assert.True(ClinicalFormService.MatchesSpecialty("cardio", """["cardio"]"""));
        Assert.False(ClinicalFormService.MatchesSpecialty("gp", """["cardio"]"""));
        Assert.False(ClinicalFormService.MatchesSpecialty(null, """["cardio"]"""));
    }
}
