/*
 File: backend/tests/Nabz.Infrastructure.Tests/UseCases/Admin/UcAdm32_34_HisInsuranceTests.cs
 Description: UC-ADM-32/33/34/35 — کاتالوگ بیمه، staging بیمار، apply، گیت تکمیل
 Parent Dependencies: ServiceHarness, FakeHisInsuranceSource
 */

using Nabz.Application.Interfaces;
using Nabz.Domain.Entities;
using Nabz.Infrastructure.Tests.Support;

namespace Nabz.Infrastructure.Tests.UseCases.Admin;

public sealed class UcAdm32_34_HisInsuranceTests
{
    [Fact]
    public async Task UC_ADM_32_Sync_UpsertsByExternalId_AndTracksInactive()
    {
        var h = new ServiceHarness();
        var clinicId = Guid.NewGuid();
        h.Store.Clinics.Add(new Clinic { Id = clinicId, Name = "کلینیک" });
        h.HisSource.Insurances.Add(new HisInsuranceSourceRow("101", "SAME", "بانک توسعه", true, false));
        h.HisSource.Insurances.Add(new HisInsuranceSourceRow("102", "SAME", "سازمان دیگر", true, false));
        h.HisSource.Insurances.Add(new HisInsuranceSourceRow("103", null, "قدیمی", false, false));

        var svc = h.CreateHisInsuranceService();
        var result = await svc.SyncAsync(clinicId);

        Assert.Equal(3, result.Upserted);
        var all = await svc.ListAsync(clinicId, activeOnly: false);
        Assert.Equal(3, all.Count);
        Assert.Contains(all, x => x.ExternalId == "101" && x.IsActive);
        Assert.Contains(all, x => x.ExternalId == "103" && !x.IsActive);

        h.HisSource.Insurances.Clear();
        h.HisSource.Insurances.Add(new HisInsuranceSourceRow("101", "SAME", "بانک توسعه", false, false));
        var r2 = await svc.SyncAsync(clinicId);
        Assert.Equal(1, r2.Deactivated);
        var again = await svc.ListAsync(clinicId, activeOnly: false);
        Assert.Contains(again, x => x.ExternalId == "101" && !x.IsActive);
    }

    [Fact]
    public async Task UC_ADM_01_CreateWithoutHisLink_Ok()
    {
        var h = new ServiceHarness();
        var clinicId = Guid.NewGuid();
        h.Store.Clinics.Add(new Clinic { Id = clinicId, Name = "کلینیک" });
        var contracts = h.CreateContractService();

        var dto = await contracts.CreateAsync(clinicId, new CreateContractRequest("قرارداد آزاد", "سازمان", "C-FREE"));
        Assert.Null(dto.HisInsuranceExternalId);
    }

    [Fact]
    public async Task UC_ADM_34_Link_And_UC_ADM_33_BlockedWithoutLink()
    {
        var h = new ServiceHarness();
        var clinicId = Guid.NewGuid();
        h.Store.Clinics.Add(new Clinic { Id = clinicId, Name = "کلینیک" });
        h.HisSource.Insurances.Add(new HisInsuranceSourceRow("101", "INS-BDI", "بانک توسعه", true, false));
        await h.CreateHisInsuranceService().SyncAsync(clinicId);

        var contracts = h.CreateContractService();
        var created = await contracts.CreateAsync(clinicId, new CreateContractRequest("قرارداد", "سازمان", "C-1"));

        var blocked = await Assert.ThrowsAsync<InvalidOperationException>(
            () => contracts.SyncMembersFromHisInsuranceAsync(created.Id));
        Assert.Contains("بیمه بیمارستان", blocked.Message);

        var linked = await contracts.LinkHisInsuranceAsync(created.Id, "101");
        Assert.Equal("101", linked.HisInsuranceExternalId);
        Assert.Equal("بانک توسعه", linked.HisInsuranceTitle);

        h.HisSource.Patients.Add(("101", new HisInsurancePatientRow(
            "P-1", "0499370899", "علی", "رضایی", "09121234567",
            new DateOnly(1990, 1, 1), null, "مرد", null, null, null, null, null, true, false)));

        var sync = await contracts.SyncMembersFromHisInsuranceAsync(created.Id);
        Assert.Equal(1, sync.Upserted);
        // Sync دیگر عضو رستر نمی‌سازد
        Assert.Empty(h.Store.Members);
        Assert.Single(h.Store.HisPatientStagings);
    }

    [Fact]
    public async Task UC_ADM_33_Staging_AllowsNullPhoneAndGender()
    {
        var h = new ServiceHarness();
        var clinicId = Guid.NewGuid();
        h.Store.Clinics.Add(new Clinic { Id = clinicId, Name = "کلینیک" });
        h.HisSource.Insurances.Add(new HisInsuranceSourceRow("101", "INS", "بانک", true, false));
        await h.CreateHisInsuranceService().SyncAsync(clinicId);

        var contracts = h.CreateContractService();
        var created = await contracts.CreateAsync(clinicId, new CreateContractRequest("قرارداد", "سازمان", "C-G", null, "101"));

        h.HisSource.Patients.Add(("101", new HisInsurancePatientRow(
            "P-2", "0499370899", "سارا", "احمدی", null,
            null, null, null, null, null, null, null, null, true, false)));

        var sync = await contracts.SyncMembersFromHisInsuranceAsync(created.Id);
        Assert.Equal(1, sync.Upserted);
        var row = Assert.Single(sync.Rows);
        Assert.False(row.IsApplyReady);
        Assert.Contains("موبایل", row.MissingFields);
        Assert.Contains("جنسیت", row.MissingFields);
        Assert.Empty(h.Store.Members);
    }

    [Fact]
    public async Task UC_ADM_35_Apply_RequiresComplete_ThenCreatesMember()
    {
        var h = new ServiceHarness();
        var clinicId = Guid.NewGuid();
        h.Store.Clinics.Add(new Clinic { Id = clinicId, Name = "کلینیک" });
        h.HisSource.Insurances.Add(new HisInsuranceSourceRow("101", "INS", "بانک", true, false));
        await h.CreateHisInsuranceService().SyncAsync(clinicId);

        var contracts = h.CreateContractService();
        var created = await contracts.CreateAsync(clinicId, new CreateContractRequest("قرارداد", "سازمان", "C-A", null, "101"));

        h.HisSource.Patients.Add(("101", new HisInsurancePatientRow(
            "P-3", "0499370899", "علی", "رضایی", null,
            null, null, null, null, null, null, null, null, true, false)));
        var syncIncomplete = await contracts.SyncMembersFromHisInsuranceAsync(created.Id);
        var stagingId = syncIncomplete.Rows[0].Id;

        var reject = await contracts.ApplyHisPatientsAsync(created.Id, [stagingId]);
        Assert.Equal(0, reject.Applied);
        Assert.Equal(1, reject.Rejected);

        h.HisSource.Patients.Clear();
        h.HisSource.Patients.Add(("101", new HisInsurancePatientRow(
            "P-3", "0499370899", "علی", "رضایی", "09121234567",
            new DateOnly(1990, 1, 1), null, "مرد", null, null, null, null, null, true, false)));
        await contracts.SyncMembersFromHisInsuranceAsync(created.Id);

        var apply = await contracts.ApplyHisPatientsAsync(created.Id, [stagingId]);
        Assert.Equal(1, apply.Applied);
        Assert.Single(h.Store.Members);
        Assert.Equal("his", h.Store.Members[0].Source);
    }

    [Fact]
    public async Task UC_ADM_35_MapsRawGender_ViaTable_OnApplyReady()
    {
        var h = new ServiceHarness();
        var clinicId = Guid.NewGuid();
        h.Store.Clinics.Add(new Clinic { Id = clinicId, Name = "کلینیک" });
        h.HisSource.Insurances.Add(new HisInsuranceSourceRow("101", "INS", "بانک", true, false));
        await h.CreateHisInsuranceService().SyncAsync(clinicId);

        h.Store.HisExternalValueMaps.Add(new HisExternalValueMap
        {
            ClinicId = clinicId,
            DomainKey = "gender",
            ExternalValue = "3",
            NabzValue = "زن"
        });

        var contracts = h.CreateContractService();
        var created = await contracts.CreateAsync(clinicId, new CreateContractRequest("قرارداد", "سازمان", "C-G", null, "101"));

        h.HisSource.Patients.Add(("101", new HisInsurancePatientRow(
            "P-4", "0499370899", "سارا", "احمدی", "09121234567",
            null, "1368/04/12", "3", null, null, null, null, null, true, false)));

        var sync = await contracts.SyncMembersFromHisInsuranceAsync(created.Id);
        Assert.True(sync.Rows[0].IsApplyReady);
        Assert.Equal("زن", sync.Rows[0].GenderNabz);

        var apply = await contracts.ApplyHisPatientsAsync(created.Id, [sync.Rows[0].Id]);
        Assert.Equal(1, apply.Applied);
        Assert.Equal("زن", h.Store.Persons.Single().Gender);
    }

    [Fact]
    public async Task UC_ADM_33_MapsMaritalAndJobCategory_ViaTable()
    {
        var h = new ServiceHarness();
        var clinicId = Guid.NewGuid();
        h.Store.Clinics.Add(new Clinic { Id = clinicId, Name = "کلینیک" });
        h.HisSource.Insurances.Add(new HisInsuranceSourceRow("101", "INS", "بانک", true, false));
        await h.CreateHisInsuranceService().SyncAsync(clinicId);

        h.Store.HisExternalValueMaps.Add(new HisExternalValueMap
        {
            ClinicId = clinicId,
            DomainKey = "marital_status",
            ExternalValue = "M",
            NabzValue = "متأهل"
        });
        h.Store.HisExternalValueMaps.Add(new HisExternalValueMap
        {
            ClinicId = clinicId,
            DomainKey = "job_category",
            ExternalValue = "OPS",
            NabzValue = "عملیات و فنی"
        });
        h.Store.HisExternalValueMaps.Add(new HisExternalValueMap
        {
            ClinicId = clinicId,
            DomainKey = "department",
            ExternalValue = "D-01",
            NabzValue = "بهره‌برداری"
        });

        var contracts = h.CreateContractService();
        var created = await contracts.CreateAsync(clinicId, new CreateContractRequest("قرارداد", "سازمان", "C-M", null, "101"));

        h.HisSource.Patients.Add(("101", new HisInsurancePatientRow(
            "P-5", "0499370899", "علی", "رضایی", "09121234567",
            new DateOnly(1990, 1, 1), null, "مرد", null, null, "M", "D-01", "OPS", true, false)));

        var sync = await contracts.SyncMembersFromHisInsuranceAsync(created.Id);
        var row = Assert.Single(sync.Rows);
        Assert.Equal("متأهل", row.MaritalStatusNabz);
        Assert.Equal("عملیات و فنی", row.JobCategoryNabz);
        Assert.Equal("بهره‌برداری", row.DepartmentNabz);

        var apply = await contracts.ApplyHisPatientsAsync(created.Id, [row.Id]);
        Assert.Equal(1, apply.Applied);
        var member = Assert.Single(h.Store.Members);
        Assert.Equal("متأهل", member.MaritalStatus);
        Assert.Equal("عملیات و فنی", member.JobCategory);
        Assert.Equal("بهره‌برداری", member.Department);
    }

    [Fact]
    public async Task UC_ADM_34_Na_ExternalIdAlreadyLinked_AndInactiveRejected()
    {
        var h = new ServiceHarness();
        var clinicId = Guid.NewGuid();
        h.Store.Clinics.Add(new Clinic { Id = clinicId, Name = "کلینیک" });
        h.HisSource.Insurances.Add(new HisInsuranceSourceRow("101", "INS-BDI", "بانک توسعه", true, false));
        h.HisSource.Insurances.Add(new HisInsuranceSourceRow("199", "OFF", "غیرفعال", false, false));
        await h.CreateHisInsuranceService().SyncAsync(clinicId);

        var contracts = h.CreateContractService();
        var a = await contracts.CreateAsync(clinicId, new CreateContractRequest("الف", "سازمان", "C-A", null, "101"));
        Assert.Equal("101", a.HisInsuranceExternalId);

        var b = await contracts.CreateAsync(clinicId, new CreateContractRequest("ب", "سازمان", "C-B"));
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => contracts.LinkHisInsuranceAsync(b.Id, "101"));
        Assert.Contains("الف", ex.Message);

        var inactive = await Assert.ThrowsAsync<InvalidOperationException>(
            () => contracts.LinkHisInsuranceAsync(b.Id, "199"));
        Assert.Contains("غیرفعال", inactive.Message);
    }
}
