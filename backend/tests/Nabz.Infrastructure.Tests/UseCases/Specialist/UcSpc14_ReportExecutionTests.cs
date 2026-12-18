/*
 File: backend/tests/Nabz.Infrastructure.Tests/UseCases/Specialist/UcSpc14_ReportExecutionTests.cs
 Description: UC-SPC-14 اجرای قطعی گزارش EMR + ACL و stub بدون LLM
 Parent Dependencies: ServiceHarness, ReportExecutionService
 */

using Nabz.Application.Interfaces;
using Nabz.Application.Reports;
using Nabz.Domain.Enums;

namespace Nabz.Infrastructure.Tests.UseCases.Specialist;

public sealed class UcSpc14_ReportExecutionTests
{
    private static string DefinitionWithFormsAndStub() => """
        {
          "version": 1,
          "parameters": [
            { "name": "patientId", "type": "guid", "required": true }
          ],
          "dataSources": [
            { "key": "profile", "sourceId": "patient.profile" },
            { "key": "forms", "sourceId": "patient.form_responses" },
            { "key": "docs", "sourceId": "patient.documents_meta" }
          ],
          "blocks": [
            {
              "id": "hdr",
              "type": "text_template",
              "template": "نام: {{profile.fullName}}"
            },
            {
              "id": "ans",
              "type": "table",
              "binding": "forms.answers",
              "columns": [
                { "key": "itemCode", "header": "کد" },
                { "key": "value", "header": "مقدار" }
              ]
            },
            {
              "id": "ai",
              "type": "ai_summary_stub",
              "label": "خلاصهٔ هوشمند"
            }
          ]
        }
        """;

    [Fact]
    public async Task UcSpc14_Specialist_Execute_Published_BindsText_AndStubDisabled()
    {
        var h = new Support.ServiceHarness();
        var clinicId = h.SeedClinic();
        var (patient, _) = h.SeedPatient(clinicId);
        var tplSvc = h.CreateReportTemplateService();
        var created = await tplSvc.UpsertAsync(clinicId, new UpsertReportTemplateRequest(
            null, "emr-run", "اجرا", DefinitionWithFormsAndStub()), "admin");
        await tplSvc.PublishAsync(clinicId, created.Id, "admin");

        var exec = h.CreateReportExecutionService();
        var model = await exec.ExecuteAsync(
            clinicId,
            new ExecuteReportRequest(created.Id, patient.Id),
            "spc",
            ["Specialist"]);

        Assert.Equal(patient.Id, model.PatientId);
        var text = Assert.Single(model.Blocks, b => b.Id == "hdr");
        Assert.Contains("بیمار تست", text.Text);
        var stub = Assert.Single(model.Blocks, b => b.Type == ReportBlockTypes.AiSummaryStub);
        Assert.Equal("disabled_stub", stub.Status);
        // هدر فارسی ستون از تعریف قالب به رندر پاس می‌شود (UC-SPC-14 UI)
        var table = Assert.Single(model.Blocks, b => b.Id == "ans");
        Assert.NotNull(table.Columns);
        Assert.Contains(table.Columns!, c => c.Key == "itemCode" && c.Header == "کد");
        Assert.Contains(table.Columns!, c => c.Key == "value" && c.Header == "مقدار");
        Assert.Contains(h.Store.PlatformAudit, a => a.Action == "REPORT_EXECUTE");
    }

    [Fact]
    public async Task UcSpc14_Specialist_RejectsDraft()
    {
        var h = new Support.ServiceHarness();
        var clinicId = h.SeedClinic();
        var (patient, _) = h.SeedPatient(clinicId);
        var tplSvc = h.CreateReportTemplateService();
        var created = await tplSvc.UpsertAsync(clinicId, new UpsertReportTemplateRequest(
            null, "emr-draft", "پیش‌نویس", DefinitionWithFormsAndStub()), "admin");

        var exec = h.CreateReportExecutionService();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            exec.ExecuteAsync(clinicId, new ExecuteReportRequest(created.Id, patient.Id), "spc", ["Specialist"]));
    }

    [Fact]
    public async Task UcSpc14_Admin_Preview_SkipsFormResponsesSource()
    {
        var h = new Support.ServiceHarness();
        var clinicId = h.SeedClinic();
        var (patient, _) = h.SeedPatient(clinicId);
        var tplSvc = h.CreateReportTemplateService();
        var created = await tplSvc.UpsertAsync(clinicId, new UpsertReportTemplateRequest(
            null, "emr-admin", "پیش‌نمایش", DefinitionWithFormsAndStub()), "admin");
        await tplSvc.PublishAsync(clinicId, created.Id, "admin");

        var exec = h.CreateReportExecutionService();
        var model = await exec.ExecuteAsync(
            clinicId,
            new ExecuteReportRequest(created.Id, patient.Id),
            "admin",
            ["Admin"]);

        Assert.Contains(ApprovedReportDataSourceIds.PatientFormResponses, model.SkippedSources);
        Assert.Contains(ApprovedReportDataSourceIds.PatientDocumentsMeta, model.SkippedSources);
        Assert.True(model.DataSnapshot.ContainsKey("profile"));
    }

    [Fact]
    public async Task UcSpc14_OwnerRole_Forbidden()
    {
        var h = new Support.ServiceHarness();
        var clinicId = h.SeedClinic();
        var (patient, _) = h.SeedPatient(clinicId);
        var tplSvc = h.CreateReportTemplateService();
        var created = await tplSvc.UpsertAsync(clinicId, new UpsertReportTemplateRequest(
            null, "emr-own", "ممنوع", DefinitionWithFormsAndStub()), "admin");
        await tplSvc.PublishAsync(clinicId, created.Id, "admin");

        var exec = h.CreateReportExecutionService();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            exec.ExecuteAsync(clinicId, new ExecuteReportRequest(created.Id, patient.Id), "own", ["Owner"]));
    }

    private static string DefinitionWithClinical() => """
        {
          "version": 1,
          "parameters": [
            { "name": "patientId", "type": "guid", "required": true }
          ],
          "dataSources": [
            { "key": "profile", "sourceId": "patient.profile" },
            { "key": "clinical", "sourceId": "patient.clinical_form_responses" },
            { "key": "visitMeta", "sourceId": "patient.open_visit_meta" }
          ],
          "blocks": [
            {
              "id": "clin",
              "type": "table",
              "binding": "clinical.answers",
              "columns": [
                { "key": "itemCode", "header": "کد" },
                { "key": "value", "header": "مقدار" }
              ]
            }
          ]
        }
        """;

    [Fact]
    [Trait("UC", "UC-SPC-14")]
    public async Task UcSpc14_Specialist_ClinicalSource_BindsVisitAnswers()
    {
        var h = new Support.ServiceHarness();
        var clinicId = h.SeedClinic();
        var (patient, _) = h.SeedPatient(clinicId);
        var specialistId = Guid.NewGuid();
        var clinical = h.CreateClinicalFormService();
        var adminId = Guid.NewGuid();
        var form = await clinical.UpsertDefinitionAsync(
            clinicId, adminId, true, null, "rpt_c1", "فرم گزارش", null, "{}", null);
        await clinical.UpsertStructureAsync(form.Id, adminId, true,
            [new FormSectionUpsert(null, "S1", "ب", 1, null)],
            [new FormItemUpsert(null, "S1", "Q1", "س", "text", false, 1, null, null, null, "{}")]);
        await clinical.PublishAsync(form.Id, adminId, true);
        var visit = await clinical.EnsureOpenVisitAsync(clinicId, patient.Id, specialistId);
        await clinical.SaveResponseAsync(
            patient.Id, form.Id, visit.Id, specialistId, FormResponseStatus.Draft,
            [new FormAnswerInput("Q1", null, "یافتهٔ بالینی", null, false)]);

        var tplSvc = h.CreateReportTemplateService();
        var created = await tplSvc.UpsertAsync(clinicId, new UpsertReportTemplateRequest(
            null, "emr-clin", "بالینی", DefinitionWithClinical()), "admin");
        await tplSvc.PublishAsync(clinicId, created.Id, "admin");

        var exec = h.CreateReportExecutionService();
        var model = await exec.ExecuteAsync(
            clinicId,
            new ExecuteReportRequest(created.Id, patient.Id, new Dictionary<string, string>
            {
                ["visitId"] = visit.Id.ToString()
            }),
            "spc",
            ["Specialist"]);

        Assert.DoesNotContain(ApprovedReportDataSourceIds.PatientClinicalFormResponses, model.SkippedSources);
        Assert.True(model.DataSnapshot.ContainsKey("clinical"));
        var table = Assert.Single(model.Blocks, b => b.Id == "clin");
        Assert.NotNull(table.Rows);
        Assert.Contains(table.Rows!, r =>
            r.TryGetValue("value", out var v) && v.Contains("یافته", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("UC", "UC-SPC-14")]
    public async Task UcSpc14_Admin_Preview_SkipsClinicalSources()
    {
        var h = new Support.ServiceHarness();
        var clinicId = h.SeedClinic();
        var (patient, _) = h.SeedPatient(clinicId);
        var tplSvc = h.CreateReportTemplateService();
        var created = await tplSvc.UpsertAsync(clinicId, new UpsertReportTemplateRequest(
            null, "emr-clin-admin", "پیش‌نمایش بالینی", DefinitionWithClinical()), "admin");
        await tplSvc.PublishAsync(clinicId, created.Id, "admin");

        var exec = h.CreateReportExecutionService();
        var model = await exec.ExecuteAsync(
            clinicId,
            new ExecuteReportRequest(created.Id, patient.Id),
            "admin",
            ["Admin"]);

        Assert.Contains(ApprovedReportDataSourceIds.PatientClinicalFormResponses, model.SkippedSources);
        Assert.Contains(ApprovedReportDataSourceIds.PatientOpenVisitMeta, model.SkippedSources);
    }

    [Fact]
    [Trait("UC", "UC-SPC-14")]
    public async Task UcSpc14_ClinicalSource_NoOpenVisit_ReturnsEmptyAnswers()
    {
        var h = new Support.ServiceHarness();
        var clinicId = h.SeedClinic();
        var (patient, _) = h.SeedPatient(clinicId);
        var tplSvc = h.CreateReportTemplateService();
        var created = await tplSvc.UpsertAsync(clinicId, new UpsertReportTemplateRequest(
            null, "emr-clin-empty", "بدون ویزیت", DefinitionWithClinical()), "admin");
        await tplSvc.PublishAsync(clinicId, created.Id, "admin");

        var exec = h.CreateReportExecutionService();
        var model = await exec.ExecuteAsync(
            clinicId,
            new ExecuteReportRequest(created.Id, patient.Id),
            "spc",
            ["Specialist"]);

        Assert.True(model.DataSnapshot.ContainsKey("clinical"));
        var table = Assert.Single(model.Blocks, b => b.Id == "clin");
        Assert.True(table.Rows is null || table.Rows.Count == 0);
    }

    [Fact]
    [Trait("UC", "UC-SPC-14")]
    public async Task UcSpc14_ClinicalSource_VisitIdOtherPatient_Throws()
    {
        var h = new Support.ServiceHarness();
        var clinicId = h.SeedClinic();
        var (patient, _) = h.SeedPatient(clinicId);
        var (other, _) = h.SeedPatient(clinicId);
        var specialistId = Guid.NewGuid();
        var clinical = h.CreateClinicalFormService();
        var otherVisit = await clinical.EnsureOpenVisitAsync(clinicId, other.Id, specialistId);

        var tplSvc = h.CreateReportTemplateService();
        var created = await tplSvc.UpsertAsync(clinicId, new UpsertReportTemplateRequest(
            null, "emr-clin-nc", "visit غلط", DefinitionWithClinical()), "admin");
        await tplSvc.PublishAsync(clinicId, created.Id, "admin");

        var exec = h.CreateReportExecutionService();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            exec.ExecuteAsync(
                clinicId,
                new ExecuteReportRequest(created.Id, patient.Id, new Dictionary<string, string>
                {
                    ["visitId"] = otherVisit.Id.ToString()
                }),
                "spc",
                ["Specialist"]));
    }

    [Fact]
    [Trait("UC", "UC-SPC-14")]
    public void UcSpc14_EmrBasicV2_SeedJson_Validates()
    {
        // هم‌شکل seed AppDataSeeder.emr-basic-v2 — جلوگیری از drift اسکیما
        const string json = """
            {"version":1,"parameters":[{"name":"patientId","type":"guid","required":true},{"name":"visitId","type":"guid","required":false}],"dataSources":[{"key":"profile","sourceId":"patient.profile"},{"key":"flags","sourceId":"patient.intake_flags"},{"key":"forms","sourceId":"patient.form_responses"},{"key":"clinical","sourceId":"patient.clinical_form_responses"},{"key":"visitMeta","sourceId":"patient.open_visit_meta"},{"key":"docs","sourceId":"patient.documents_meta"}],"blocks":[{"id":"hdr","type":"text_template","title":"سربرگ","template":"بیمار: {{profile.fullName}} — پیش‌پذیرش: {{flags.intakeCompleted}}"},{"id":"ans","type":"table","title":"پاسخ پیش‌پذیرش","binding":"forms.answers","columns":[{"key":"itemCode","header":"کد"},{"key":"label","header":"سؤال"},{"key":"value","header":"مقدار"}]},{"id":"clin","type":"table","title":"پاسخ بالینی ویزیت","binding":"clinical.answers","columns":[{"key":"itemCode","header":"کد"},{"key":"label","header":"سؤال"},{"key":"value","header":"مقدار"}]},{"id":"docchart","type":"chart","title":"مدارک","chartType":"bar","seriesBinding":"docs.chart"},{"id":"ai","type":"ai_summary_stub","label":"خلاصهٔ هوشمند (غیرفعال — غیرقطعی)","piiPolicy":"deny"}]}
            """;
        var doc = ReportTemplateDefinitionValidator.ParseAndValidate(json);
        Assert.Contains(doc.DataSources, d => d.SourceId == ApprovedReportDataSourceIds.PatientClinicalFormResponses);
        Assert.Contains(doc.DataSources, d => d.SourceId == ApprovedReportDataSourceIds.PatientOpenVisitMeta);
    }
}
