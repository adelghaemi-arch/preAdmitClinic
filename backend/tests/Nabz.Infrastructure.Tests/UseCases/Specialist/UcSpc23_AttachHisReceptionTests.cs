/*
 File: backend/tests/Nabz.Infrastructure.Tests/UseCases/Specialist/UcSpc23_AttachHisReceptionTests.cs
 Description: UC-SPC-23 — اتصال/قطع HisReception به ClinicalVisit باز
 Parent Dependencies: ServiceHarness, TestIdentityHelper
 */

using Nabz.Domain.Entities;
using Nabz.Infrastructure.Tests.Support;

namespace Nabz.Infrastructure.Tests.UseCases.Specialist;

public sealed class UcSpc23_AttachHisReceptionTests
{
    [Fact]
    [Trait("UC", "UC-SPC-23")]
    public async Task UC_SPC_23_AttachAndDetach_OnOpenVisit()
    {
        var h = new ServiceHarness();
        var clinicId = Guid.NewGuid();
        h.Store.Clinics.Add(new Clinic { Id = clinicId, Name = "ک" });
        var person = TestIdentityHelper.AddPerson(h.Store, "09120000002", "سارا", "ا", "0011223340");
        var patient = TestIdentityHelper.AddPatient(h.Store, clinicId, person);
        var user = TestIdentityHelper.AddUser(h.Store, person);

        var clinical = h.CreateClinicalFormService();
        var visit = await clinical.EnsureOpenVisitAsync(clinicId, patient.Id, user.Id);

        var attached = await clinical.AttachHisReceptionAsync(visit.Id, "318791", "170");
        Assert.Equal("318791", attached.ExternalHisReceptionId);
        Assert.Equal("170", attached.HisInsuranceExternalId);

        var detached = await clinical.AttachHisReceptionAsync(visit.Id, null, null);
        Assert.Null(detached.ExternalHisReceptionId);
        Assert.Null(detached.HisInsuranceExternalId);
    }

    [Fact]
    [Trait("UC", "UC-SPC-23")]
    public async Task UC_SPC_23_Attach_OnClosedVisit_Throws()
    {
        var h = new ServiceHarness();
        var clinicId = Guid.NewGuid();
        h.Store.Clinics.Add(new Clinic { Id = clinicId, Name = "ک" });
        var person = TestIdentityHelper.AddPerson(h.Store, "09120000003", "رضا", "ح", "0079028748");
        var patient = TestIdentityHelper.AddPatient(h.Store, clinicId, person);
        var user = TestIdentityHelper.AddUser(h.Store, person);

        var clinical = h.CreateClinicalFormService();
        var visit = await clinical.EnsureOpenVisitAsync(clinicId, patient.Id, user.Id);
        await clinical.CloseVisitAsync(visit.Id, user.Id);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => clinical.AttachHisReceptionAsync(visit.Id, "1", null));
        Assert.Contains("بسته", ex.Message);
    }
}
