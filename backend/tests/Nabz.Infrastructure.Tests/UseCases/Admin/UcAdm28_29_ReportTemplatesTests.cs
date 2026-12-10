/*
 File: backend/tests/Nabz.Infrastructure.Tests/UseCases/Admin/UcAdm28_29_ReportTemplatesTests.cs
 Description: UC-ADM-28/29 قالب گزارش EMR — upsert/publish/ممیزی و رد اسکیمای نامعتبر
 Parent Dependencies: ServiceHarness, ReportTemplateService
 */

using Nabz.Application.Interfaces;
using Nabz.Domain.Enums;

namespace Nabz.Infrastructure.Tests.UseCases.Admin;

public sealed class UcAdm28_29_ReportTemplatesTests
{
    private static string MinimalDefinition() => """
        {
          "version": 1,
          "parameters": [{ "name": "patientId", "type": "guid", "required": true }],
          "dataSources": [
            { "key": "profile", "sourceId": "patient.profile" },
            { "key": "flags", "sourceId": "patient.intake_flags" }
          ],
          "blocks": [
            {
              "id": "hdr",
              "type": "text_template",
              "title": "سربرگ",
              "template": "بیمار: {{profile.fullName}} — پیش‌پذیرش: {{flags.intakeCompleted}}"
            },
            {
              "id": "ai1",
              "type": "ai_summary_stub",
              "label": "خلاصهٔ هوشمند (غیرفعال)"
            }
          ]
        }
        """;

    [Fact]
    public async Task UcAdm28_Upsert_CreatesDraft_AndAudit()
    {
        var h = new Support.ServiceHarness();
        var clinicId = h.SeedClinic();
        var svc = h.CreateReportTemplateService();

        var dto = await svc.UpsertAsync(clinicId, new UpsertReportTemplateRequest(
            null, "emr-basic", "گزارش پایه EMR", MinimalDefinition()), "admin-actor");

        Assert.Equal(ReportTemplateStatus.Draft, dto.Status);
        Assert.Equal("emr-basic", dto.Code);
        Assert.Contains(h.Store.PlatformAudit, a => a.Action == "REPORT_TEMPLATE_UPSERT");
    }

    [Fact]
    public async Task UcAdm28_Upsert_RejectsUnknownDataSource()
    {
        var h = new Support.ServiceHarness();
        var clinicId = h.SeedClinic();
        var svc = h.CreateReportTemplateService();
        var bad = """
            {"version":1,"parameters":[],"dataSources":[{"key":"x","sourceId":"patient.sql_free"}],
             "blocks":[{"id":"t","type":"text_template","template":"hi"}]}
            """;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            svc.UpsertAsync(clinicId, new UpsertReportTemplateRequest(null, "bad", "بد", bad), "a"));
    }

    [Fact]
    public async Task UcAdm29_Publish_SetsPublished_AndAudit()
    {
        var h = new Support.ServiceHarness();
        var clinicId = h.SeedClinic();
        var svc = h.CreateReportTemplateService();
        var created = await svc.UpsertAsync(clinicId, new UpsertReportTemplateRequest(
            null, "emr-pub", "گزارش", MinimalDefinition()), "admin");

        var published = await svc.PublishAsync(clinicId, created.Id, "admin");

        Assert.Equal(ReportTemplateStatus.Published, published.Status);
        Assert.Contains(h.Store.PlatformAudit, a => a.Action == "REPORT_TEMPLATE_PUBLISH");
    }

    [Fact]
    public async Task UcAdm28_CannotEditPublishedDirectly()
    {
        var h = new Support.ServiceHarness();
        var clinicId = h.SeedClinic();
        var svc = h.CreateReportTemplateService();
        var created = await svc.UpsertAsync(clinicId, new UpsertReportTemplateRequest(
            null, "emr-lock", "گزارش", MinimalDefinition()), "admin");
        await svc.PublishAsync(clinicId, created.Id, "admin");

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            svc.UpsertAsync(clinicId, new UpsertReportTemplateRequest(
                created.Id, "emr-lock", "تغییر", MinimalDefinition()), "admin"));
    }
}
