/*
 File: backend/tests/Nabz.Infrastructure.Tests/UseCases/Admin/UcAdm44_PacsSkeletonTests.cs
 Description: UC-ADM-44 — فهرست PACS خالی‌امن بدون فید
 Parent Dependencies: PacsStudyService, FakePacsStudyRepository
 */

using Nabz.Domain.Entities;
using Nabz.Infrastructure.Services;
using Nabz.Infrastructure.Tests.Fakes;
using Nabz.Infrastructure.Tests.Support;

namespace Nabz.Infrastructure.Tests.UseCases.Admin;

public sealed class UcAdm44_PacsSkeletonTests
{
    [Fact]
    [Trait("UC", "UC-ADM-44")]
    public async Task UC_ADM_44_ListByPatient_EmptyWhenNoFeed()
    {
        var h = new ServiceHarness();
        var clinicId = Guid.NewGuid();
        h.Store.Clinics.Add(new Clinic { Id = clinicId, Name = "ک" });
        var patientId = Guid.NewGuid();
        var repo = new FakePacsStudyRepository(h.Store);
        var svc = new PacsStudyService(repo);
        var list = await svc.ListByPatientAsync(patientId);
        Assert.Empty(list);
    }
}
