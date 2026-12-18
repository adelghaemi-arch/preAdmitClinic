/*
 File: backend/tests/Nabz.Infrastructure.Tests/UseCases/Owner/UcCmp02_07_CompanionOpsTests.cs
 Description: UC-CMP-02 لینک؛ UC-CMP-07 چک‌این manage؛ follow رد
 Parent Dependencies: ServiceHarness, TestIdentityHelper
 */

using Nabz.Domain.Entities;
using Nabz.Domain.Enums;
using Nabz.Infrastructure.Tests.Support;

namespace Nabz.Infrastructure.Tests.UseCases.Owner;

public sealed class UcCmp02_07_CompanionOpsTests
{
    [Fact]
    [Trait("UC", "UC-CMP-02")]
    public async Task UC_CMP_02_Link_By_Qr_And_NationalId()
    {
        var h = new ServiceHarness();
        var clinicId = Guid.NewGuid();
        h.Store.Clinics.Add(new Clinic { Id = clinicId, Name = "ک" });

        var ownerPerson = TestIdentityHelper.AddPerson(h.Store, "09121110031", "سارا", "مالکی", "0499370899");
        ownerPerson.Gender = "زن";
        var ownerUser = TestIdentityHelper.AddUser(h.Store, ownerPerson);
        h.Store.Roles.Add(new UserRoleAssignment { UserId = ownerUser.Id, Role = AppRole.Owner });
        var patient = new Patient
        {
            Id = Guid.NewGuid(),
            ClinicId = clinicId,
            PersonId = ownerPerson.Id,
            Person = ownerPerson,
            OwnerUserId = ownerUser.Id,
            QrToken = "qrwave9cmp02",
            IntakeCompleted = true
        };
        h.Store.Patients.Add(patient);

        var companionPerson = TestIdentityHelper.AddPerson(h.Store, "09121110032", "رضا", "همراهی", "0079028748");
        var companionUser = TestIdentityHelper.AddUser(h.Store, companionPerson);
        h.Store.Roles.Add(new UserRoleAssignment { UserId = companionUser.Id, Role = AppRole.Owner });

        var svc = h.CreateCompanionLinkService();
        var linked = await svc.LinkAsync(companionUser.Id, new Application.Interfaces.LinkCompanionRequest(
            "qrwave9cmp02", "0499370899", "spouse", "manage"));

        Assert.Equal(patient.Id, linked.PatientId);
        Assert.Equal("manage", linked.Permission);
        Assert.Equal("spouse", linked.Relationship);

        var list = await svc.ListMineAsync(companionUser.Id);
        Assert.Single(list);
    }

    [Fact]
    [Trait("UC", "UC-CMP-07")]
    public async Task UC_CMP_07_Manage_CheckIn_Ok_Follow_Denied()
    {
        var h = new ServiceHarness();
        var clinicId = Guid.NewGuid();
        h.Store.Clinics.Add(new Clinic { Id = clinicId, Name = "ک" });

        var ownerPerson = TestIdentityHelper.AddPerson(h.Store, "09121110033", "نادر", "نوری", "0012345679");
        ownerPerson.Gender = "مرد";
        var ownerUser = TestIdentityHelper.AddUser(h.Store, ownerPerson);
        h.Store.Roles.Add(new UserRoleAssignment { UserId = ownerUser.Id, Role = AppRole.Owner });
        var patient = new Patient
        {
            Id = Guid.NewGuid(),
            ClinicId = clinicId,
            PersonId = ownerPerson.Id,
            Person = ownerPerson,
            OwnerUserId = ownerUser.Id,
            QrToken = "qrwave9cmp07",
            IntakeCompleted = true
        };
        h.Store.Patients.Add(patient);

        var companionPerson = TestIdentityHelper.AddPerson(h.Store, "09121110034", "مینا", "پیگیر", "0011223340");
        var companionUser = TestIdentityHelper.AddUser(h.Store, companionPerson);
        h.Store.Roles.Add(new UserRoleAssignment { UserId = companionUser.Id, Role = AppRole.Owner });

        var links = h.CreateCompanionLinkService();
        await links.LinkAsync(companionUser.Id, new Application.Interfaces.LinkCompanionRequest(
            "qrwave9cmp07", "0012345679", "parent", "manage"));

        var station = new DayVisitStation
        {
            Id = Guid.NewGuid(),
            ClinicId = clinicId,
            PatientId = patient.Id,
            VisitDate = DateOnly.FromDateTime(DateTime.UtcNow),
            RoomCode = "PULMO",
            TitleFa = "ریه",
            StepOrder = 1,
            Status = DayVisitStationStatuses.Waiting
        };
        h.Store.DayVisitStations.Add(station);

        var day = h.CreateDayOfVisitService();
        var ok = await day.CheckInAsync(station.Id, companionUser.Id);
        Assert.Equal(DayVisitStationStatuses.CheckedIn, ok.Status);

        // follow-only برای کاربر دیگر
        var followerPerson = TestIdentityHelper.AddPerson(h.Store, "09121110035", "علی", "فقط‌پیگیری", "8000000008");
        var follower = TestIdentityHelper.AddUser(h.Store, followerPerson);
        h.Store.Roles.Add(new UserRoleAssignment { UserId = follower.Id, Role = AppRole.Owner });
        h.Store.CompanionLinks.Add(new CompanionLink
        {
            CompanionUserId = follower.Id,
            PatientId = patient.Id,
            Relationship = "relative",
            Permission = "follow",
            VisJourney = true
        });

        var station2 = new DayVisitStation
        {
            Id = Guid.NewGuid(),
            ClinicId = clinicId,
            PatientId = patient.Id,
            VisitDate = DateOnly.FromDateTime(DateTime.UtcNow),
            RoomCode = "LAB",
            TitleFa = "آزمایش",
            StepOrder = 2,
            Status = DayVisitStationStatuses.Waiting
        };
        h.Store.DayVisitStations.Add(station2);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            day.CheckInAsync(station2.Id, follower.Id));
    }
}
