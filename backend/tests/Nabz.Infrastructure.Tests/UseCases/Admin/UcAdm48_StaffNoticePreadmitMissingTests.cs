/*
 File: backend/tests/Nabz.Infrastructure.Tests/UseCases/Admin/UcAdm48_StaffNoticePreadmitMissingTests.cs
 Description: UC-ADM-48 / UC-PLT-19 — اعلان خلاصه پیش‌پذیرش غایب برای Admin/Platform
 Parent Dependencies: ServiceHarness
 */

using Nabz.Domain.Entities;
using Nabz.Domain.Enums;
using Nabz.Infrastructure.Services;
using Nabz.Infrastructure.Tests.Support;

namespace Nabz.Infrastructure.Tests.UseCases.Admin;

public sealed class UcAdm48_StaffNoticePreadmitMissingTests
{
    [Fact]
    [Trait("UC", "UC-ADM-48")]
    public async Task UC_ADM_48_GetChart_IntakeCompletedWithoutSubmitted_CreatesStaffNotice()
    {
        var h = new ServiceHarness();
        h.SeedPlatformSettings();
        var clinicId = h.SeedClinic();
        var (patient, _) = h.SeedPatient(clinicId);
        patient.IntakeCompleted = true;
        h.SeedPublishedForm(clinicId);

        var chart = await h.CreatePatientService().GetChartAsync(patient.Id);

        Assert.NotNull(chart);
        Assert.NotEqual("Submitted", chart!.FormStatus);
        Assert.Single(h.Store.StaffNotices);
        var n = h.Store.StaffNotices[0];
        Assert.Equal(StaffNoticeKinds.PreadmitSummaryMissing, n.Kind);
        Assert.Equal(patient.Id, n.PatientId);
        Assert.Contains("Admin", n.AudienceRoles);
        Assert.Contains("Platform", n.AudienceRoles);
        Assert.Contains(StaffNoticeService.PreadmitMissingBody, n.Body);
    }

    [Fact]
    [Trait("UC", "UC-ADM-48")]
    public async Task UC_ADM_48_Ensure_IsIdempotent_DoesNotDuplicateOpenNotice()
    {
        var h = new ServiceHarness();
        h.SeedPlatformSettings();
        var clinicId = h.SeedClinic();
        var (patient, _) = h.SeedPatient(clinicId);
        patient.IntakeCompleted = true;
        h.SeedPublishedForm(clinicId);
        var patients = h.CreatePatientService();

        await patients.GetChartAsync(patient.Id);
        await patients.GetIntakeStatusAsync(patient.Id);

        Assert.Single(h.Store.StaffNotices);
    }

    [Fact]
    [Trait("UC", "UC-PLT-19")]
    public async Task UC_PLT_19_ListAndAcknowledge_ForPlatformAudience()
    {
        var h = new ServiceHarness();
        var clinicId = h.SeedClinic();
        var (patient, _) = h.SeedPatient(clinicId);
        var svc = h.CreateStaffNoticeService();

        await svc.EnsurePreadmitSummaryMissingAsync(clinicId, patient.Id, "رام‌تین باقری");
        var list = await svc.ListAsync("Platform", clinicId: null, acknowledged: false);
        Assert.Single(list);

        var actor = Guid.NewGuid();
        await svc.AcknowledgeAsync(list[0].Id, actor);
        var open = await svc.ListAsync("Platform", null, acknowledged: false);
        Assert.Empty(open);
        var ack = await svc.ListAsync("Admin", clinicId, acknowledged: true);
        Assert.Single(ack);
        Assert.True(ack[0].Acknowledged);
    }

    [Fact]
    [Trait("UC", "UC-ADM-48")]
    public async Task UC_ADM_48_SubmittedPreadmit_DoesNotCreateNotice()
    {
        var h = new ServiceHarness();
        h.SeedPlatformSettings();
        var clinicId = h.SeedClinic();
        var (patient, owner) = h.SeedPatient(clinicId);
        patient.IntakeCompleted = true;
        var (formId, _, itemCode) = h.SeedPublishedForm(clinicId);
        var forms = h.CreateFormService();
        await forms.SaveResponseAsync(
            patient.Id, formId, FormResponseStatus.Submitted,
            [new Nabz.Application.Interfaces.FormAnswerInput(itemCode, null, "بله", null, false)], owner.Id);

        await h.CreatePatientService().GetChartAsync(patient.Id);

        Assert.Empty(h.Store.StaffNotices);
    }
}
