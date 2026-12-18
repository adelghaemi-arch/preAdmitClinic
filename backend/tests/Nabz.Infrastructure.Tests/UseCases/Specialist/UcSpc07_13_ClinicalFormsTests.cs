/*
 File: backend/tests/Nabz.Infrastructure.Tests/UseCases/Specialist/UcSpc07_13_ClinicalFormsTests.cs
 Description: UC-SPC-09..13 تکمیل بالینی + منع طراحی پزشک؛ UC-ADM-27 طراحی کلینیک
 Parent Dependencies: ServiceHarness, ClinicalFormService
 */

using Nabz.Application.Interfaces;
using Nabz.Domain.Entities;
using Nabz.Domain.Enums;
using Nabz.Infrastructure.Tests.Support;

namespace Nabz.Infrastructure.Tests.UseCases.Specialist;

public sealed class UcSpc07_13_ClinicalFormsTests
{
    [Fact]
    [Trait("UC", "UC-SPC-07")]
    public async Task UC_SPC_07_Retired_Specialist_CannotCreateClinicalForm()
    {
        var h = new ServiceHarness();
        var clinicId = h.SeedClinic();
        var specialistId = Guid.NewGuid();
        var svc = h.CreateClinicalFormService();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            svc.UpsertDefinitionAsync(
                clinicId, specialistId, asClinicAdmin: false,
                null, "spc_cardio_v1", "شرح‌حال قلب", null, """{"gender":"همه"}""", 10));
    }

    [Fact]
    [Trait("UC", "UC-ADM-27")]
    public async Task UC_ADM_27_Admin_CreatesClinicClinicalForm()
    {
        var h = new ServiceHarness();
        var clinicId = h.SeedClinic();
        var adminId = Guid.NewGuid();
        var svc = h.CreateClinicalFormService();

        var created = await svc.UpsertDefinitionAsync(
            clinicId, adminId, asClinicAdmin: true,
            null, "clinic_ortho_v1", "فرم ارتوپدی کلینیک", null, "{}", 5);

        Assert.Equal("Clinic", created.OwnerScope);
        Assert.Null(created.OwnerUserId);
    }

    [Fact]
    [Trait("UC", "UC-SPC-08")]
    public async Task UC_SPC_08_Retired_Specialist_CannotPublish()
    {
        var h = new ServiceHarness();
        var clinicId = h.SeedClinic();
        var adminId = Guid.NewGuid();
        var specialistId = Guid.NewGuid();
        var svc = h.CreateClinicalFormService();
        var created = await svc.UpsertDefinitionAsync(
            clinicId, adminId, true, null, "spc_a", "فرم الف", null, "{}", null);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            svc.PublishAsync(created.Id, specialistId, asClinicAdmin: false));
    }

    [Fact]
    [Trait("UC", "UC-SPC-10")]
    public async Task UC_SPC_10_DraftPartial_DoesNotRequireAllFields()
    {
        var h = new ServiceHarness();
        var clinicId = h.SeedClinic();
        var (patient, _) = h.SeedPatient(clinicId);
        var specialistId = Guid.NewGuid();
        var (formId, itemCode) = await SeedPublishedClinicalAsync(h, clinicId);
        var svc = h.CreateClinicalFormService();
        var visit = await svc.EnsureOpenVisitAsync(clinicId, patient.Id, specialistId);

        var saved = await svc.SaveResponseAsync(
            patient.Id, formId, visit.Id, specialistId, FormResponseStatus.Draft,
            [new FormAnswerInput(itemCode, null, "درد قفسه سینه", null, false)]);

        Assert.Equal("Draft", saved.Status);
        Assert.Single(saved.Answers);
    }

    [Fact]
    [Trait("UC", "UC-SPC-11")]
    public async Task UC_SPC_11_ConceptHydrate_PrefillsSharedCoding()
    {
        var h = new ServiceHarness();
        var clinicId = h.SeedClinic();
        var (patient, _) = h.SeedPatient(clinicId);
        var specialistId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var svc = h.CreateClinicalFormService();

        var formA = await svc.UpsertDefinitionAsync(clinicId, adminId, true, null, "f_a", "A", null, "{}", null);
        await svc.UpsertStructureAsync(formA.Id, adminId, true,
            [new FormSectionUpsert(null, "S1", "بخش", 1, null)],
            [new FormItemUpsert(null, "S1", "BP_SYS", "فشار سیستول", "number", false, 1, null, null, null,
                """{"loinc":"8480-6"}""")]);
        await svc.PublishAsync(formA.Id, adminId, true);

        var formB = await svc.UpsertDefinitionAsync(clinicId, adminId, true, null, "f_b", "B", null, "{}", null);
        await svc.UpsertStructureAsync(formB.Id, adminId, true,
            [new FormSectionUpsert(null, "S1", "بخش", 1, null)],
            [new FormItemUpsert(null, "S1", "SYS2", "سیستول ۲", "number", false, 1, null, null, null,
                """{"loinc":"8480-6"}""")]);
        await svc.PublishAsync(formB.Id, adminId, true);

        var visit = await svc.EnsureOpenVisitAsync(clinicId, patient.Id, specialistId);
        await svc.SaveResponseAsync(patient.Id, formA.Id, visit.Id, specialistId, FormResponseStatus.Draft,
            [new FormAnswerInput("BP_SYS", null, "120", null, false)]);

        var hydrate = await svc.HydrateAsync(formB.Id, patient.Id, visit.Id, specialistId);
        Assert.Contains(hydrate.PrefillAnswers, a => a.ItemCode == "SYS2" && a.ValueRaw == "120");
    }

    [Fact]
    [Trait("UC", "UC-SPC-11")]
    public async Task UC_SPC_11_Personnel_DoesNotPrefillSharedRecordGuid()
    {
        var h = new ServiceHarness();
        var clinicId = h.SeedClinic();
        var (patient, _) = h.SeedPatient(clinicId);
        var specialistId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var svc = h.CreateClinicalFormService();

        // coding مشترک قدیمی (umls یکسان) — شناسه پرونده نباید روی شماره پرسنلی بنشیند
        const string sharedUmls = """{"umls":["C1301944"],"snomed":["422549004"]}""";
        const string personnelCoding = """{"umls":["C1301944"],"snomed":["398724002"],"aiTags":["personnelCode"]}""";

        var form = await svc.UpsertDefinitionAsync(clinicId, adminId, true, null, "f_pers", "پرسنلی", null, "{}", null);
        await svc.UpsertStructureAsync(form.Id, adminId, true,
            [new FormSectionUpsert(null, "S1", "دموگرافیک", 1, null)],
            [
                new FormItemUpsert(null, "S1", "VH_recordId", "شناسه پرونده", "text", false, 1, null, null, null, sharedUmls),
                new FormItemUpsert(null, "S1", "VH_personnel", "شماره پرسنلی", "text", false, 2, null, null, null, personnelCoding),
            ]);
        await svc.PublishAsync(form.Id, adminId, true);

        var visit = await svc.EnsureOpenVisitAsync(clinicId, patient.Id, specialistId);
        await svc.SaveResponseAsync(patient.Id, form.Id, visit.Id, specialistId, FormResponseStatus.Draft,
            [new FormAnswerInput("VH_recordId", null, patient.Id.ToString(), null, false)]);

        var hydrate = await svc.HydrateAsync(form.Id, patient.Id, visit.Id, specialistId);
        Assert.DoesNotContain(
            hydrate.PrefillAnswers,
            a => a.ItemCode == "VH_personnel"
                 && !string.IsNullOrWhiteSpace(a.ValueRaw)
                 && Guid.TryParse(a.ValueRaw, out _));
        Assert.Contains(
            hydrate.PrefillAnswers,
            a => a.ItemCode == "VH_recordId" && a.ValueRaw == patient.Id.ToString());
    }

    [Fact]
    [Trait("UC", "UC-SPC-11")]
    public async Task UC_SPC_11_ClearAnswer_PersistsEmpty_AndBlocksConceptReprefill()
    {
        var h = new ServiceHarness();
        var clinicId = h.SeedClinic();
        var (patient, _) = h.SeedPatient(clinicId);
        var specialistId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var svc = h.CreateClinicalFormService();

        var form = await svc.UpsertDefinitionAsync(clinicId, adminId, true, null, "f_clear", "Clear", null, "{}", null);
        await svc.UpsertStructureAsync(form.Id, adminId, true,
            [new FormSectionUpsert(null, "S1", "بخش", 1, null)],
            [new FormItemUpsert(null, "S1", "FIND_PICK", "یافته اصلی", "select", false, 1, null, null, null,
                """{"snomed":"404684003"}""")]);
        await svc.PublishAsync(form.Id, adminId, true);

        var visit = await svc.EnsureOpenVisitAsync(clinicId, patient.Id, specialistId);
        await svc.SaveResponseAsync(patient.Id, form.Id, visit.Id, specialistId, FormResponseStatus.Draft,
            [new FormAnswerInput("FIND_PICK", null, "Not performed", null, false)]);

        await svc.SaveResponseAsync(patient.Id, form.Id, visit.Id, specialistId, FormResponseStatus.Draft,
            [new FormAnswerInput("FIND_PICK", null, null, null, false)]);

        var hydrate = await svc.HydrateAsync(form.Id, patient.Id, visit.Id, specialistId);
        var mine = Assert.Single(hydrate.MyResponse!.Answers, a => a.ItemCode == "FIND_PICK");
        Assert.True(string.IsNullOrWhiteSpace(mine.ValueRaw));
        Assert.DoesNotContain(hydrate.PrefillAnswers, a => a.ItemCode == "FIND_PICK" && !string.IsNullOrWhiteSpace(a.ValueRaw));
    }

    [Fact]
    [Trait("UC", "UC-SPC-12")]
    public async Task UC_SPC_12_PeerResponses_AreReadOnlyFilledSections()
    {
        var h = new ServiceHarness();
        var clinicId = h.SeedClinic();
        var (patient, _) = h.SeedPatient(clinicId);
        var authorA = Guid.NewGuid();
        var authorB = Guid.NewGuid();
        var (formId, itemCode) = await SeedPublishedClinicalAsync(h, clinicId);
        var svc = h.CreateClinicalFormService();
        var visit = await svc.EnsureOpenVisitAsync(clinicId, patient.Id, authorA);

        await svc.SaveResponseAsync(patient.Id, formId, visit.Id, authorA, FormResponseStatus.Draft,
            [new FormAnswerInput(itemCode, null, "یافتهٔ همکار", null, false)]);

        var peers = await svc.ListPeerResponsesAsync(patient.Id, authorB, visit.Id);
        Assert.Single(peers);
        Assert.Equal(authorA, peers[0].AuthorUserId);
        Assert.NotEmpty(peers[0].Sections);
        Assert.All(peers[0].Sections.SelectMany(s => s.FilledAnswers),
            a => Assert.False(string.IsNullOrWhiteSpace(a.ValueRaw) && string.IsNullOrWhiteSpace(a.ValueCode)));
    }

    [Fact]
    [Trait("UC", "UC-SPC-13")]
    public async Task UC_SPC_13_InvokePeerTemplate_CreatesOwnResponse()
    {
        var h = new ServiceHarness();
        var clinicId = h.SeedClinic();
        var (patient, _) = h.SeedPatient(clinicId);
        var otherDoc = Guid.NewGuid();
        var (formId, itemCode) = await SeedPublishedClinicalAsync(h, clinicId);
        var svc = h.CreateClinicalFormService();
        var visit = await svc.EnsureOpenVisitAsync(clinicId, patient.Id, otherDoc);

        var mine = await svc.SaveResponseAsync(
            patient.Id, formId, visit.Id, otherDoc, FormResponseStatus.Draft,
            [new FormAnswerInput(itemCode, null, "نسخهٔ من", null, false)]);

        Assert.Equal(otherDoc, mine.AuthorUserId);
        Assert.Equal(formId, mine.FormId);
    }

    [Fact]
    [Trait("UC", "UC-SPC-09")]
    public async Task UC_SPC_09_FormQueue_OrdersByAudienceThenSort()
    {
        var h = new ServiceHarness();
        var clinicId = h.SeedClinic();
        var (patient, _) = h.SeedPatient(clinicId);
        patient.Person.Gender = "مرد";
        var specialistId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var svc = h.CreateClinicalFormService();

        var general = await svc.UpsertDefinitionAsync(clinicId, adminId, true, null, "g", "عمومی", null,
            """{"gender":"همه"}""", 1);
        await svc.PublishAsync(general.Id, adminId, true);

        var male = await svc.UpsertDefinitionAsync(clinicId, adminId, true, null, "m", "مردانه", null,
            """{"gender":"مرد"}""", 50);
        await svc.PublishAsync(male.Id, adminId, true);

        var visit = await svc.EnsureOpenVisitAsync(clinicId, patient.Id, specialistId);
        var queue = await svc.GetFormQueueAsync(clinicId, patient.Id, specialistId, visit.Id);

        Assert.True(queue.Count >= 2);
        Assert.Equal(male.Id, queue[0].FormId);
        Assert.True(queue[0].AudienceMatch);
    }

    /// <summary>ضدتداخل: فرم بالینی Published نباید IntakeCompleted پیش‌پذیرش را بلاک کند.</summary>
    [Fact]
    [Trait("UC", "UC-OWN-04")]
    public async Task ClinicalPublished_DoesNotBlockPreAdmitIntake()
    {
        var h = new ServiceHarness();
        var clinicId = h.SeedClinic();
        var (patient, owner) = h.SeedPatient(clinicId);
        var (preAdmitId, _, itemCode) = h.SeedPublishedForm(clinicId);

        var adminId = Guid.NewGuid();
        var clinical = h.CreateClinicalFormService();
        var clinicalForm = await clinical.UpsertDefinitionAsync(
            clinicId, adminId, true, null, "clin_block_test", "بالینی", null,
            """{"gender":"همه"}""", 0);
        await clinical.PublishAsync(clinicalForm.Id, adminId, true);

        var forms = h.CreateFormService();
        var saved = await forms.SaveResponseAsync(
            patient.Id, preAdmitId, FormResponseStatus.Submitted,
            [new FormAnswerInput(itemCode, null, "بله", null, false)], owner.Id);

        Assert.Equal("Submitted", saved.Status);
        Assert.True(h.Store.Patients.Single(p => p.Id == patient.Id).IntakeCompleted);
    }

    [Fact]
    [Trait("UC", "UC-ADM-27")]
    public async Task ClinicClinical_CannotReusePreAdmitCode()
    {
        var h = new ServiceHarness();
        var clinicId = h.SeedClinic();
        h.SeedPublishedForm(clinicId, "cancer_screening_male_v02");
        var svc = h.CreateClinicalFormService();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            svc.UpsertDefinitionAsync(clinicId, Guid.NewGuid(), true, null,
                "cancer_screening_male_v02", "تلاش برخورد", null, "{}", null));
        Assert.Contains("پیش‌پذیرش", ex.Message);
    }

    [Fact]
    [Trait("UC", "UC-ADM-27")]
    public async Task Specialist_CannotMutateClinicScopedClinicalForm()
    {
        var h = new ServiceHarness();
        var clinicId = h.SeedClinic();
        var adminId = Guid.NewGuid();
        var specialistId = Guid.NewGuid();
        var svc = h.CreateClinicalFormService();
        var clinicForm = await svc.UpsertDefinitionAsync(
            clinicId, adminId, true, null, "clinic_only", "کلینیک", null, "{}", null);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            svc.PublishAsync(clinicForm.Id, specialistId, asClinicAdmin: false));
    }

    private static async Task<(Guid FormId, string ItemCode)> SeedPublishedClinicalAsync(
        ServiceHarness h, Guid clinicId)
    {
        var adminId = Guid.NewGuid();
        var svc = h.CreateClinicalFormService();
        var created = await svc.UpsertDefinitionAsync(
            clinicId, adminId, asClinicAdmin: true, null, $"clin_{Guid.NewGuid():N}"[..8],
            "فرم بالینی تست", null, "{}", null);
        const string itemCode = "CLIN_Q1";
        await svc.UpsertStructureAsync(created.Id, adminId, true,
            [new FormSectionUpsert(null, "S1", "بخش ۱", 1, null)],
            [new FormItemUpsert(null, "S1", itemCode, "سؤال", "text", false, 1, null, null, null, "{}")]);
        await svc.PublishAsync(created.Id, adminId, true);
        return (created.Id, itemCode);
    }
}
