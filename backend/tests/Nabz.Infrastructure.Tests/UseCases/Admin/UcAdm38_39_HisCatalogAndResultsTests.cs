/*
 File: backend/tests/Nabz.Infrastructure.Tests/UseCases/Admin/UcAdm38_39_HisCatalogAndResultsTests.cs
 Description: UC-ADM-38 کاتالوگ؛ UC-ADM-39 نتایج seed؛ هشدار بدون ویو
 Parent Dependencies: ServiceHarness, FakeHisInsuranceSource
 */

using Nabz.Application.Interfaces;
using Nabz.Domain.Entities;
using Nabz.Infrastructure.Tests.Support;

namespace Nabz.Infrastructure.Tests.UseCases.Admin;

public sealed class UcAdm38_39_HisCatalogAndResultsTests
{
    [Fact]
    [Trait("UC", "UC-ADM-38")]
    public async Task UC_ADM_38_SyncCatalog_UpsertsByKindExternalId()
    {
        var h = new ServiceHarness();
        var clinicId = Guid.NewGuid();
        h.Store.Clinics.Add(new Clinic { Id = clinicId, Name = "ک" });
        h.HisSource.Catalog.Add(new HisCatalogSourceRow(
            HisCatalogKinds.Doctor, "D1", "12", "دکتر تست", true, ParentExternalId: "S1"));
        h.HisSource.Catalog.Add(new HisCatalogSourceRow(
            HisCatalogKinds.ServiceGroup, "SG1", null, "Hematology", true));

        var sync = await h.CreateHisCatalogService().SyncAsync(clinicId);
        Assert.Equal(2, sync.Upserted);
        Assert.Equal(1, sync.ByKind[HisCatalogKinds.Doctor]);
        Assert.Equal(1, sync.ByKind[HisCatalogKinds.ServiceGroup]);

        var doctors = await h.CreateHisCatalogService().ListAsync(clinicId, HisCatalogKinds.Doctor);
        Assert.Single(doctors);
        Assert.Equal("D1", doctors[0].ExternalId);
        Assert.Equal("S1", doctors[0].ParentExternalId);
    }

    [Fact]
    [Trait("UC", "UC-ADM-39")]
    public async Task UC_ADM_39_SyncResults_FromSeed_AndWarningPassThrough()
    {
        var h = new ServiceHarness();
        var clinicId = Guid.NewGuid();
        h.Store.Clinics.Add(new Clinic { Id = clinicId, Name = "ک" });
        h.HisSource.ReceptionResults.Add(new HisReceptionResultSourceRow(
            "9001", "L1", "SVC1", "CBC", "آزمایشگاه", "done", "12.3"));
        h.HisSource.ReceptionResultsWarning = "ویوی نتیجه غایب است.";

        var sync = await h.CreateHisReceptionResultService().SyncForReceptionAsync(clinicId, "9001");
        Assert.Equal(1, sync.Upserted);
        Assert.Contains("غایب", sync.Warning);

        var list = await h.CreateHisReceptionResultService().ListByReceptionAsync(clinicId, "9001");
        Assert.Single(list);
        Assert.Equal("CBC", list[0].Title);
    }

    [Fact]
    [Trait("UC", "UC-ADM-39")]
    public async Task UC_ADM_39_ListByPatient_UsesLinkedReceptions()
    {
        var h = new ServiceHarness();
        var clinicId = Guid.NewGuid();
        h.Store.Clinics.Add(new Clinic { Id = clinicId, Name = "ک" });
        var person = TestIdentityHelper.AddPerson(h.Store, "09120000001", "علی", "ر", "0499370899");
        var patient = TestIdentityHelper.AddPatient(h.Store, clinicId, person);
        h.Store.HisReceptions.Add(new HisReception
        {
            ClinicId = clinicId,
            HisInsuranceExternalId = "101",
            ExternalReceptionId = "9001",
            PersonId = person.Id,
            FirstName = "علی",
            LastName = "ر",
            NationalId = "0499370899"
        });
        h.Store.HisReceptionResults.Add(new HisReceptionResult
        {
            ClinicId = clinicId,
            ExternalReceptionId = "9001",
            ExternalLineId = "L1",
            Title = "ECG"
        });

        var list = await h.CreateHisReceptionResultService().ListByPatientReceptionsAsync(patient.Id);
        Assert.Single(list);
        Assert.Equal("ECG", list[0].Title);
    }
}
