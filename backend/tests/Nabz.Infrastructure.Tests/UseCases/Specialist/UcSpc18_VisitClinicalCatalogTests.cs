/*
 File: backend/tests/Nabz.Infrastructure.Tests/UseCases/Specialist/UcSpc18_VisitClinicalCatalogTests.cs
 Description: UC-SPC-18 / UC-ADM-30 — کاتالوگ ویزیت Clinical، resolve آرایه CodingJson، hydrate
 Parent Dependencies: FormConceptCoding, ClinicalFormService, FormCatalogSeedParser, ServiceHarness
 */

using Nabz.Application.Interfaces;
using Nabz.Domain.Enums;
using Nabz.Infrastructure.Forms;
using Nabz.Infrastructure.Tests.Support;

namespace Nabz.Infrastructure.Tests.UseCases.Specialist;

public sealed class UcSpc18_VisitClinicalCatalogTests
{
    [Fact]
    [Trait("UC", "UC-SPC-11")]
    public void FormConceptCoding_ReadsFirstArrayElement()
    {
        var r = FormConceptCoding.Resolve(
            "BP_SYS",
            """{"umls":["C0871470"],"snomed":["271649006"],"loinc":["8480-6"],"icd10":[]}""");
        Assert.Equal("umls", r.System);
        Assert.Equal("C0871470", r.ConceptKey);

        var loincOnly = FormConceptCoding.Resolve(
            "HR",
            """{"umls":[],"snomed":[],"loinc":["8867-4"],"icd10":[]}""");
        Assert.Equal("loinc", loincOnly.System);
        Assert.Equal("8867-4", loincOnly.ConceptKey);
    }

    [Fact]
    [Trait("UC", "UC-ADM-30")]
    public async Task UC_ADM_30_ImportVisitClinicalPackage_SeedsClinicForms()
    {
        var h = new ServiceHarness();
        var clinicId = h.SeedClinic();
        var svc = h.CreateClinicalFormService();

        var package = MinimalVisitPackage();
        var result = await svc.ImportPackageAsync(clinicId, package);

        Assert.Equal(2, result.ImportedForms);
        Assert.Contains("visit_health_v1", result.Codes);
        Assert.Contains("visit_ecg_v1", result.Codes);

        var health = h.Store.Forms.Single(f => f.Code == "visit_health_v1");
        Assert.Equal(FormKind.Clinical, health.Kind);
        Assert.Equal(FormOwnerScope.Clinic, health.OwnerScope);
        Assert.Equal(FormPublishStatus.Published, health.Status);
        Assert.True(h.Store.FormItems.Count(i => i.FormId == health.Id) >= 2);
    }

    [Fact]
    [Trait("UC", "UC-SPC-18")]
    public async Task UC_SPC_18_Hydrate_UsesArrayCodingFromVisitSeed()
    {
        var h = new ServiceHarness();
        var clinicId = h.SeedClinic();
        var (patient, _) = h.SeedPatient(clinicId);
        patient.Person.Gender = "مرد";
        var specialistId = Guid.NewGuid();
        var svc = h.CreateClinicalFormService();

        await svc.ImportPackageAsync(clinicId, MinimalVisitPackage());
        var health = h.Store.Forms.Single(f => f.Code == "visit_health_v1");
        var ecg = h.Store.Forms.Single(f => f.Code == "visit_ecg_v1");

        var visit = await svc.EnsureOpenVisitAsync(clinicId, patient.Id, specialistId);
        await svc.SaveResponseAsync(
            patient.Id, health.Id, visit.Id, specialistId, FormResponseStatus.Draft,
            [new FormAnswerInput("VH_bp_sys", null, "125", null, false)]);

        var hydrate = await svc.HydrateAsync(ecg.Id, patient.Id, visit.Id, specialistId);
        Assert.Contains(hydrate.PrefillAnswers, a => a.ItemCode == "ECG_bp_sys" && a.ValueRaw == "125");
    }

    private static FormPackageDto MinimalVisitPackage()
    {
        var healthCoding = """{"umls":["C0871470"],"snomed":["271649006"],"loinc":["8480-6"],"icd10":[],"conceptKind":"vital","aiTags":["vital"],"redFlagOnYes":false}""";
        var ecgCoding = """{"umls":["C0871470"],"snomed":["271649006"],"loinc":["8480-6"],"icd10":[],"conceptKind":"measurement","aiTags":[],"redFlagOnYes":false}""";
        var gynCoding = """{"umls":["C0031809"],"snomed":["5880005"],"loinc":[],"icd10":[],"conceptKind":"exam","aiTags":[],"redFlagOnYes":false}""";

        return new FormPackageDto(2,
        [
            new FormPackageFormDto(
                "visit_health_v1", "پرونده جامع سلامت", 1, "published", 1, null,
                """{"gender":"همه","ageMin":null,"ageMax":null,"maritalStatuses":[]}""",
                [
                    new FormPackageSectionDto("VH_VITALS", "علائم حیاتی", 1, null, null),
                    new FormPackageSectionDto("VH_GYN", "زنان", 2, null, null)
                ],
                [
                    new FormPackageItemDto(
                        "VH_VITALS", "VH_bp_sys", "فشار سیستول", "number", false, 1,
                        "[]", null, "never", null, false, null, healthCoding),
                    new FormPackageItemDto(
                        "VH_GYN", "VH_gyn_exam", "معاینه زنان", "yn_unk", false, 2,
                        """[{"field":"gender","op":"eq","value":"زن"}]""",
                        null, "optional", null, false, null, gynCoding)
                ]),
            new FormPackageFormDto(
                "visit_ecg_v1", "نوار قلب", 1, "published", 2, null,
                """{"gender":"همه"}""",
                [new FormPackageSectionDto("ECG_MEAS", "اندازه‌گیری", 1, null, null)],
                [
                    new FormPackageItemDto(
                        "ECG_MEAS", "ECG_bp_sys", "فشار (اشتراک مفهومی)", "number", false, 1,
                        "[]", null, "never", null, false, null, ecgCoding)
                ])
        ]);
    }
}
