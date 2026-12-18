/*
 File: backend/tests/Nabz.Infrastructure.Tests/UseCases/Admin/UcAdm36_HisReceptionTests.cs
 Description: UC-ADM-36 — sync/list HisReception؛ چند مراجعه per NID؛ سقف؛ بدون ساخت عضو
 Parent Dependencies: ServiceHarness, FakeHisInsuranceSource
 */

using Nabz.Application.Interfaces;
using Nabz.Domain.Entities;
using Nabz.Infrastructure.Tests.Support;

namespace Nabz.Infrastructure.Tests.UseCases.Admin;

public sealed class UcAdm36_HisReceptionTests
{
    [Fact]
    [Trait("UC", "UC-ADM-36")]
    public async Task UC_ADM_36_Sync_UpsertsMultipleReceptions_SameNid_LinksPerson()
    {
        var h = new ServiceHarness();
        var clinicId = Guid.NewGuid();
        h.Store.Clinics.Add(new Clinic { Id = clinicId, Name = "کلینیک" });
        h.HisSource.Insurances.Add(new HisInsuranceSourceRow("101", "INS", "بانک", true, false));
        await h.CreateHisInsuranceService().SyncAsync(clinicId);

        var contracts = h.CreateContractService();
        var created = await contracts.CreateAsync(clinicId, new CreateContractRequest("قرارداد", "سازمان", "C-R", null, "101"));

        var person = TestIdentityHelper.AddPerson(
            h.Store, "09121234567", "علی", "رضایی", "0499370899", gender: "مرد");
        var member = TestIdentityHelper.AddMember(h.Store, created.Id, person);

        h.HisSource.Receptions.Add(("101", new HisReceptionSourceRow(
            "1001", "0499370899", "علی", "رضایی", "09121234567", "1",
            new DateOnly(2025, 6, 1), false)));
        h.HisSource.Receptions.Add(("101", new HisReceptionSourceRow(
            "1002", "0499370899", "علی", "رضایی", "09121234567", "1",
            new DateOnly(2025, 11, 1), false)));
        // HisOnly NID — بدون عضو
        h.HisSource.Receptions.Add(("101", new HisReceptionSourceRow(
            "2001", "0079028748", "رضا", "حسینی", null, "1",
            new DateOnly(2025, 8, 1), false)));

        var svc = h.CreateHisReceptionService();
        var sync = await svc.SyncAsync(created.Id, new DateOnly(2025, 1, 1), null);
        Assert.Equal(3, sync.Upserted);
        Assert.Equal(2, sync.LinkedPerson); // دو مراجعهٔ علی
        Assert.Equal(3, h.Store.HisReceptions.Count);
        Assert.Empty(h.Store.Members.Where(m => m.Id != member.Id)); // عضو جدید ساخته نشد

        var list = await svc.ListAsync(created.Id, memberId: member.Id);
        Assert.Equal(2, list.Count);
        Assert.All(list, r => Assert.Equal(member.Id, r.MatchedMemberId));
    }

    [Fact]
    [Trait("UC", "UC-ADM-36")]
    public async Task UC_ADM_36_Sync_RequiresInsuranceLink()
    {
        var h = new ServiceHarness();
        var clinicId = Guid.NewGuid();
        h.Store.Clinics.Add(new Clinic { Id = clinicId, Name = "کلینیک" });
        var contracts = h.CreateContractService();
        var created = await contracts.CreateAsync(clinicId, new CreateContractRequest("آزاد", "سازمان", "C-F"));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => h.CreateHisReceptionService().SyncAsync(created.Id, null, null));
        Assert.Contains("بیمه بیمارستان", ex.Message);
    }

    [Fact]
    [Trait("UC", "UC-ADM-36")]
    public async Task UC_ADM_36_Sync_RespectsMaxCap()
    {
        var h = new ServiceHarness();
        var clinicId = Guid.NewGuid();
        h.Store.Clinics.Add(new Clinic { Id = clinicId, Name = "کلینیک" });
        h.HisSource.Insurances.Add(new HisInsuranceSourceRow("101", "INS", "بانک", true, false));
        await h.CreateHisInsuranceService().SyncAsync(clinicId);
        var contracts = h.CreateContractService();
        var created = await contracts.CreateAsync(clinicId, new CreateContractRequest("قرارداد", "سازمان", "C-C", null, "101"));

        for (var i = 0; i < 5; i++)
        {
            h.HisSource.Receptions.Add(("101", new HisReceptionSourceRow(
                $"R{i}", "0499370899", "علی", "رضایی", null, null,
                new DateOnly(2025, 1, 1 + i), false)));
        }

        var svc = h.CreateHisReceptionService(maxReceptions: 3);
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => svc.SyncAsync(created.Id, new DateOnly(2025, 1, 1), null));
        Assert.Contains("سقف", ex.Message);
    }

    [Fact]
    [Trait("UC", "UC-ADM-36")]
    public async Task UC_ADM_36_List_HidesCancelled_ByDefault()
    {
        var h = new ServiceHarness();
        var clinicId = Guid.NewGuid();
        h.Store.Clinics.Add(new Clinic { Id = clinicId, Name = "کلینیک" });
        h.HisSource.Insurances.Add(new HisInsuranceSourceRow("101", "INS", "بانک", true, false));
        await h.CreateHisInsuranceService().SyncAsync(clinicId);
        var contracts = h.CreateContractService();
        var created = await contracts.CreateAsync(clinicId, new CreateContractRequest("قرارداد", "سازمان", "C-X", null, "101"));

        h.HisSource.Receptions.Add(("101", new HisReceptionSourceRow(
            "1", "0499370899", "علی", "رضایی", null, null, new DateOnly(2025, 5, 1), false)));
        h.HisSource.Receptions.Add(("101", new HisReceptionSourceRow(
            "2", "0499370899", "علی", "رضایی", null, null, new DateOnly(2025, 5, 2), true)));

        var svc = h.CreateHisReceptionService();
        await svc.SyncAsync(created.Id, new DateOnly(2025, 1, 1), null);

        var active = await svc.ListAsync(created.Id);
        Assert.Single(active);
        Assert.False(active[0].IsCancelled);

        var all = await svc.ListAsync(created.Id, includeCancelled: true);
        Assert.Equal(2, all.Count);
    }
}
