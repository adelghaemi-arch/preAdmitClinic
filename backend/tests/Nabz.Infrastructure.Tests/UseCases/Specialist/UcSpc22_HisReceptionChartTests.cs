/*
 File: backend/tests/Nabz.Infrastructure.Tests/UseCases/Specialist/UcSpc22_HisReceptionChartTests.cs
 Description: UC-SPC-22 / UC-ADM-37 — ListByPatient HisReception؛ Na بدون بیمار؛ فیلتر لغو
 Parent Dependencies: ServiceHarness, TestIdentityHelper
 */

using Nabz.Domain.Entities;
using Nabz.Infrastructure.Tests.Support;

namespace Nabz.Infrastructure.Tests.UseCases.Specialist;

public sealed class UcSpc22_HisReceptionChartTests
{
    [Fact]
    [Trait("UC", "UC-SPC-22")]
    public async Task UC_SPC_22_ListByPatient_ReturnsLinkedReceptions_HidesCancelled()
    {
        var h = new ServiceHarness();
        var clinicId = Guid.NewGuid();
        h.Store.Clinics.Add(new Clinic { Id = clinicId, Name = "کلینیک" });

        var person = TestIdentityHelper.AddPerson(
            h.Store, "09121234567", "علی", "رضایی", "0499370899", gender: "مرد");
        var patient = TestIdentityHelper.AddPatient(h.Store, clinicId, person);

        h.Store.HisReceptions.Add(new HisReception
        {
            ClinicId = clinicId,
            HisInsuranceExternalId = "101",
            ExternalReceptionId = "1001",
            PersonId = person.Id,
            NationalId = "0499370899",
            FirstName = "علی",
            LastName = "رضایی",
            ReceptionDate = new DateOnly(2025, 6, 1),
            IsCancelled = false
        });
        h.Store.HisReceptions.Add(new HisReception
        {
            ClinicId = clinicId,
            HisInsuranceExternalId = "101",
            ExternalReceptionId = "1002",
            PersonId = person.Id,
            NationalId = "0499370899",
            FirstName = "علی",
            LastName = "رضایی",
            ReceptionDate = new DateOnly(2025, 11, 1),
            IsCancelled = true
        });
        // Person دیگر — نباید دیده شود
        var other = TestIdentityHelper.AddPerson(
            h.Store, "09121111111", "رضا", "حسینی", "0079028748");
        h.Store.HisReceptions.Add(new HisReception
        {
            ClinicId = clinicId,
            HisInsuranceExternalId = "101",
            ExternalReceptionId = "2001",
            PersonId = other.Id,
            NationalId = "0079028748",
            FirstName = "رضا",
            LastName = "حسینی",
            ReceptionDate = new DateOnly(2025, 8, 1),
            IsCancelled = false
        });

        var svc = h.CreateHisReceptionService();
        var active = await svc.ListByPatientAsync(patient.Id);
        Assert.Single(active);
        Assert.Equal("1001", active[0].ExternalReceptionId);
        Assert.Equal(person.Id, active[0].PersonId);

        var all = await svc.ListByPatientAsync(patient.Id, includeCancelled: true);
        Assert.Equal(2, all.Count);
    }

    [Fact]
    [Trait("UC", "UC-SPC-22")]
    [Trait("UC", "UC-ADM-37")]
    public async Task UC_SPC_22_ListByPatient_MissingPatient_Throws()
    {
        var h = new ServiceHarness();
        var svc = h.CreateHisReceptionService();
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => svc.ListByPatientAsync(Guid.NewGuid()));
        Assert.Contains("بیمار", ex.Message);
    }

    [Fact]
    [Trait("UC", "UC-ADM-37")]
    public async Task UC_ADM_37_ListByPatient_EmptyWhenNoLink()
    {
        var h = new ServiceHarness();
        var clinicId = Guid.NewGuid();
        h.Store.Clinics.Add(new Clinic { Id = clinicId, Name = "کلینیک" });
        var person = TestIdentityHelper.AddPerson(
            h.Store, "09120000001", "سارا", "احمدی", "0011223340", gender: "زن");
        var patient = TestIdentityHelper.AddPatient(h.Store, clinicId, person);

        var svc = h.CreateHisReceptionService();
        var list = await svc.ListByPatientAsync(patient.Id);
        Assert.Empty(list);
    }
}
