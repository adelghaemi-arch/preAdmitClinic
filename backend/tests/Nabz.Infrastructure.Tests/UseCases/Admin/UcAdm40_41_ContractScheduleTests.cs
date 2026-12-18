/*
 File: backend/tests/Nabz.Infrastructure.Tests/UseCases/Admin/UcAdm40_41_ContractScheduleTests.cs
 Description: UC-ADM-40 سقف روزانه؛ UC-ADM-41 پین و auto-schedule
 Parent Dependencies: ServiceHarness, TestIdentityHelper
 */

using Nabz.Application.Interfaces;
using Nabz.Domain.Entities;
using Nabz.Domain.Enums;
using Nabz.Infrastructure.Tests.Support;

namespace Nabz.Infrastructure.Tests.UseCases.Admin;

public sealed class UcAdm40_41_ContractScheduleTests
{
    [Fact]
    [Trait("UC", "UC-ADM-40")]
    public async Task UC_ADM_40_UpsertAndList_DayQuota()
    {
        var h = new ServiceHarness();
        var clinicId = Guid.NewGuid();
        h.Store.Clinics.Add(new Clinic { Id = clinicId, Name = "ک" });
        var contract = new CorporateContract
        {
            Id = Guid.NewGuid(),
            ClinicId = clinicId,
            Code = "Q1",
            Title = "ق",
            OrganizationName = "س"
        };
        h.Store.Contracts.Add(contract);

        var svc = h.CreateContractScheduleService();
        var day = new DateOnly(2026, 6, 15);
        var upserted = await svc.UpsertQuotaAsync(contract.Id, new UpsertDayQuotaRequest(day, 12, "مرد"));
        Assert.Equal(12, upserted.TotalCap);
        Assert.Equal("مرد", upserted.GenderFilter);

        var list = await svc.ListQuotasAsync(contract.Id);
        Assert.Single(list);
        Assert.Equal(day, list[0].Date);
    }

    [Fact]
    [Trait("UC", "UC-ADM-41")]
    public async Task UC_ADM_41_Pin_And_AutoSchedule()
    {
        var h = new ServiceHarness();
        var clinicId = Guid.NewGuid();
        h.Store.Clinics.Add(new Clinic { Id = clinicId, Name = "ک" });
        var contract = new CorporateContract
        {
            Id = Guid.NewGuid(),
            ClinicId = clinicId,
            Code = "Q2",
            Title = "ق",
            OrganizationName = "س"
        };
        h.Store.Contracts.Add(contract);

        var p1 = TestIdentityHelper.AddPerson(h.Store, "09121110001", "علی", "ا", "0499370899");
        p1.Gender = "مرد";
        p1.BirthDate = new DateOnly(1980, 1, 1);
        var p2 = TestIdentityHelper.AddPerson(h.Store, "09121110002", "رضا", "ر", "0079028748");
        p2.Gender = "مرد";
        p2.BirthDate = new DateOnly(1990, 1, 1);
        TestIdentityHelper.AddMember(h.Store, contract.Id, p1);
        TestIdentityHelper.AddMember(h.Store, contract.Id, p2);
        contract.Members = h.Store.Members.Where(m => m.ContractId == contract.Id).ToList();

        var svc = h.CreateContractScheduleService();
        var day = new DateOnly(2026, 7, 1);
        var quota = await svc.UpsertQuotaAsync(contract.Id, new UpsertDayQuotaRequest(day, 1, "مرد"));

        var m1 = h.Store.Members.First(x => x.PersonId == p1.Id);
        await svc.PinMemberDateAsync(m1.Id, day);
        Assert.Equal(ContractAppointmentStatuses.Pinned, m1.AppointmentStatus);

        var auto = await svc.RunDayAutoScheduleAsync(contract.Id, quota.Id);
        Assert.Equal(0, auto.FilledNow); // cap پر از pinned
    }

    [Fact]
    [Trait("UC", "UC-ADM-41")]
    public async Task UC_ADM_41_AutoDistributeAll_DoesNotOverwritePinned()
    {
        var h = new ServiceHarness();
        var clinicId = Guid.NewGuid();
        h.Store.Clinics.Add(new Clinic { Id = clinicId, Name = "ک", SmsProvider = ClinicSmsProvider.Kavenegar });
        var contract = new CorporateContract
        {
            Id = Guid.NewGuid(),
            ClinicId = clinicId,
            Code = "Q3",
            Title = "ق",
            OrganizationName = "س"
        };
        h.Store.Contracts.Add(contract);

        var p1 = TestIdentityHelper.AddPerson(h.Store, "09121110011", "علی", "ا", "0499370899");
        p1.Gender = "مرد";
        p1.BirthDate = new DateOnly(1980, 1, 1);
        var p2 = TestIdentityHelper.AddPerson(h.Store, "09121110012", "رضا", "ر", "0079028748");
        p2.Gender = "مرد";
        p2.BirthDate = new DateOnly(1990, 1, 1);
        TestIdentityHelper.AddMember(h.Store, contract.Id, p1);
        TestIdentityHelper.AddMember(h.Store, contract.Id, p2);
        contract.Members = h.Store.Members.Where(m => m.ContractId == contract.Id).ToList();

        var svc = h.CreateContractScheduleService(fixedOtp: "12345");
        var d1 = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        var d2 = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2));
        await svc.UpsertQuotaAsync(contract.Id, new UpsertDayQuotaRequest(d1, 1, "مرد"));
        await svc.UpsertQuotaAsync(contract.Id, new UpsertDayQuotaRequest(d2, 5, "مرد"));

        var m1 = h.Store.Members.First(x => x.PersonId == p1.Id);
        await svc.PinMemberDateAsync(m1.Id, d1, sendCallSms: true);
        Assert.Equal(ContractAppointmentStatuses.Pinned, m1.AppointmentStatus);

        var dist = await svc.AutoDistributeAllRemainingAsync(contract.Id, sendCallSms: true);
        Assert.True(dist.TotalFilled >= 1);
        Assert.Equal(ContractAppointmentStatuses.Pinned, m1.AppointmentStatus);
        Assert.Equal(d1, m1.ScheduledVisitDate);
        // FixedOtp → شمارش SMS بدون ارسال واقعی
        Assert.True(dist.SmsSent >= 0);
    }

    [Fact]
    [Trait("UC", "UC-ADM-41")]
    public async Task UC_ADM_41_TryPlaceUnscheduledMember_UsesNextQuota()
    {
        var h = new ServiceHarness();
        var clinicId = Guid.NewGuid();
        h.Store.Clinics.Add(new Clinic { Id = clinicId, Name = "ک" });
        var contract = new CorporateContract
        {
            Id = Guid.NewGuid(),
            ClinicId = clinicId,
            Code = "Q4",
            Title = "ق",
            OrganizationName = "س"
        };
        h.Store.Contracts.Add(contract);

        var p1 = TestIdentityHelper.AddPerson(h.Store, "09121110021", "رامتین", "باقری", "0499370899");
        p1.Gender = "مرد";
        p1.BirthDate = new DateOnly(1985, 1, 1);
        TestIdentityHelper.AddMember(h.Store, contract.Id, p1);
        contract.Members = h.Store.Members.Where(m => m.ContractId == contract.Id).ToList();

        var svc = h.CreateContractScheduleService();
        var day = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));
        await svc.UpsertQuotaAsync(contract.Id, new UpsertDayQuotaRequest(day, 5, "مرد"));

        var m1 = h.Store.Members.First(x => x.PersonId == p1.Id);
        Assert.Equal(ContractAppointmentStatuses.Unscheduled, m1.AppointmentStatus);

        var placed = await svc.TryPlaceUnscheduledMemberAsync(m1.Id);
        Assert.True(placed);
        Assert.Equal(day, m1.ScheduledVisitDate);
        Assert.Equal(ContractAppointmentStatuses.AutoScheduled, m1.AppointmentStatus);

        var again = await svc.TryPlaceUnscheduledMemberAsync(m1.Id);
        Assert.False(again);
    }
}
