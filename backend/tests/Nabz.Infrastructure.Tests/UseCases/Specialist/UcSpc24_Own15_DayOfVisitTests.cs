/*
 File: backend/tests/Nabz.Infrastructure.Tests/UseCases/Specialist/UcSpc24_Own15_DayOfVisitTests.cs
 Description: UC-ADM-42 itinerary؛ UC-OWN-15 چک‌این؛ UC-SPC-24 فراخوان
 Parent Dependencies: ServiceHarness, TestIdentityHelper
 */

using Nabz.Domain.Entities;
using Nabz.Infrastructure.Tests.Support;

namespace Nabz.Infrastructure.Tests.UseCases.Specialist;

public sealed class UcSpc24_Own15_DayOfVisitTests
{
    [Fact]
    [Trait("UC", "UC-ADM-42")]
    [Trait("UC", "UC-OWN-15")]
    [Trait("UC", "UC-SPC-24")]
    public async Task UC_DayBridge_Ensure_CheckIn_Call()
    {
        var h = new ServiceHarness();
        var clinicId = Guid.NewGuid();
        h.Store.Clinics.Add(new Clinic { Id = clinicId, Name = "ک" });
        var contract = new CorporateContract
        {
            Id = Guid.NewGuid(),
            ClinicId = clinicId,
            Code = "D1",
            Title = "ق",
            OrganizationName = "س"
        };
        h.Store.Contracts.Add(contract);

        var person = TestIdentityHelper.AddPerson(h.Store, "09121110003", "سارا", "س", "0011223340");
        var user = TestIdentityHelper.AddUser(h.Store, person);
        var member = TestIdentityHelper.AddMember(h.Store, contract.Id, person);
        member.AssignedPathwayCode = "GEN";
        member.ScheduledVisitDate = DateOnly.FromDateTime(DateTime.UtcNow);
        member.AppointmentStatus = ContractAppointmentStatuses.Pinned;

        var patient = TestIdentityHelper.AddPatient(h.Store, clinicId, person, ownerUserId: user.Id);
        member.LinkedPatientId = patient.Id;

        var pathwayId = Guid.NewGuid();
        h.Store.PathwayDefinitions.Add(new PathwayDefinition
        {
            Id = pathwayId,
            Code = "GEN",
            Title = "عمومی"
        });
        h.Store.PathwayStationDefs.Add(new PathwayStationDef
        {
            PathwayDefinitionId = pathwayId, RoomCode = "CARDIO", TitleFa = "قلب", StepOrder = 1
        });
        h.Store.PathwayStationDefs.Add(new PathwayStationDef
        {
            PathwayDefinitionId = pathwayId, RoomCode = "LAB", TitleFa = "آزمایش", StepOrder = 2
        });

        var day = h.CreateDayOfVisitService();
        var stations = await day.EnsureDayItineraryForMemberAsync(member.Id);
        Assert.Equal(2, stations.Count);
        Assert.Equal(DayVisitStationStatuses.Waiting, stations[0].Status);
        Assert.Equal(DayVisitStationStatuses.Pending, stations[1].Status);

        var checkedIn = await day.CheckInAsync(stations[0].Id, user.Id);
        Assert.Equal(DayVisitStationStatuses.CheckedIn, checkedIn.Status);

        var called = await day.CallAsync(stations[0].Id, user.Id);
        Assert.Equal(DayVisitStationStatuses.InProgress, called.Status);

        var queue = await day.ListQueueAsync(clinicId, "CARDIO");
        Assert.Contains(queue, x => x.Id == stations[0].Id);
    }
}
