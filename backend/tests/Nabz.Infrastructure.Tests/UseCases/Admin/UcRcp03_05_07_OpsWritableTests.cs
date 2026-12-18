/*
 File: backend/tests/Nabz.Infrastructure.Tests/UseCases/Admin/UcRcp03_05_07_OpsWritableTests.cs
 Description: UC-RCP-03 پذیرش روز؛ UC-RCP-05 reorder؛ UC-RCP-07 assign
 Parent Dependencies: ServiceHarness, TestIdentityHelper
 */

using Nabz.Application.Interfaces;
using Nabz.Domain.Entities;
using Nabz.Domain.Enums;
using Nabz.Infrastructure.Tests.Support;

namespace Nabz.Infrastructure.Tests.UseCases.Admin;

public sealed class UcRcp03_05_07_OpsWritableTests
{
    [Fact]
    [Trait("UC", "UC-RCP-03")]
    public async Task UC_RCP_03_CheckInNew_CreatesItinerary()
    {
        var h = new ServiceHarness();
        var clinicId = Guid.NewGuid();
        h.Store.Clinics.Add(new Clinic { Id = clinicId, Name = "ک" });
        var contract = new CorporateContract
        {
            Id = Guid.NewGuid(),
            ClinicId = clinicId,
            Code = "R1",
            Title = "ق",
            OrganizationName = "س",
            Status = ContractStatus.Active
        };
        h.Store.Contracts.Add(contract);

        var person = TestIdentityHelper.AddPerson(h.Store, "09121110021", "مینا", "محمدی", "0499370899");
        person.Gender = "زن";
        person.BirthDate = new DateOnly(1990, 1, 1);
        TestIdentityHelper.AddMember(h.Store, contract.Id, person);

        var day = h.CreateDayOfVisitService();
        var result = await day.CheckInNewAsync(new OpsCheckInNewRequest(
            clinicId, "0499370899", "زن", ["LAB", "PULMO"], "مینا", "محمدی"));

        Assert.NotEqual(Guid.Empty, result.PatientId);
        Assert.False(string.IsNullOrWhiteSpace(result.QrToken));
        Assert.Equal(2, result.Stations.Count);
        Assert.Equal(DayVisitStationStatuses.Waiting, result.Stations[0].Status);
        Assert.Equal(DayVisitStationStatuses.Pending, result.Stations[1].Status);
    }

    [Fact]
    [Trait("UC", "UC-RCP-05")]
    [Trait("UC", "UC-RCP-07")]
    public async Task UC_RCP_05_07_Reorder_And_Assign()
    {
        var h = new ServiceHarness();
        var clinicId = Guid.NewGuid();
        h.Store.Clinics.Add(new Clinic { Id = clinicId, Name = "ک" });
        var contract = new CorporateContract
        {
            Id = Guid.NewGuid(),
            ClinicId = clinicId,
            Code = "R2",
            Title = "ق",
            OrganizationName = "س",
            Status = ContractStatus.Active
        };
        h.Store.Contracts.Add(contract);
        var person = TestIdentityHelper.AddPerson(h.Store, "09121110022", "نادر", "نوری", "0079028748");
        person.Gender = "مرد";
        person.BirthDate = new DateOnly(1985, 1, 1);
        TestIdentityHelper.AddMember(h.Store, contract.Id, person);

        var day = h.CreateDayOfVisitService();
        var created = await day.CheckInNewAsync(new OpsCheckInNewRequest(
            clinicId, "0079028748", "مرد", ["LAB", "ECG"]));
        var ids = created.Stations.Select(s => s.Id).Reverse().ToList();
        var reordered = await day.ReorderPatientStationsAsync(created.PatientId, ids);
        Assert.Equal(ids[0], reordered[0].Id);

        var assigned = await day.AssignDoctorRoomAsync(created.PatientId, "PULMO", "ریه");
        Assert.Equal("PULMO", assigned.RoomCode);
        Assert.Equal(DayVisitStationStatuses.Waiting, assigned.Status);
    }
}
