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
        var created = await clinical.UpsertDefinitionAsync(
            clinicId, specialistId, false, null, "close_f1", "فرم", null, "{}", null);
        await clinical.UpsertStructureAsync(created.Id, specialistId, false,
            [new FormSectionUpsert(null, "S1", "ب", 1, null)],
            [new FormItemUpsert(null, "S1", "Q1", "س", "text", false, 1, null, null, null, "{}")]);
        await clinical.PublishAsync(created.Id, specialistId, false);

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
        var created = await clinical.UpsertDefinitionAsync(
            clinicId, specialistId, false, null, "chart_f1", "فرم chart", null, "{}", null);
        await clinical.UpsertStructureAsync(created.Id, specialistId, false,
            [new FormSectionUpsert(null, "S1", "ب", 1, null)],
            [new FormItemUpsert(null, "S1", "Q1", "س", "text", false, 1, null, null, null, "{}")]);
        await clinical.PublishAsync(created.Id, specialistId, false);
        var visit = await clinical.EnsureOpenVisitAsync(clinicId, patient.Id, specialistId);
        await clinical.SaveResponseAsync(
            patient.Id, created.Id, visit.Id, specialistId, FormResponseStatus.Draft,
            [new FormAnswerInput("Q1", null, "یافته", null, false)]);

        var chart = await h.CreatePatientService().GetChartAsync(patient.Id);
        Assert.NotNull(chart);
        Assert.Equal(visit.Id, chart!.OpenClinicalVisitId);
        Assert.NotNull(chart.ClinicalSummaries);
        Assert.Contains(chart.ClinicalSummaries!, s => s.FormId == created.Id && s.FilledCount >= 1);
    }
}
