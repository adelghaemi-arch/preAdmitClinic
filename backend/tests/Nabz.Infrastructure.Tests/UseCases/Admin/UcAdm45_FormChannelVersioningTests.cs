/*
 File: backend/tests/Nabz.Infrastructure.Tests/UseCases/Admin/UcAdm45_FormChannelVersioningTests.cs
 Description: UC-ADM-45 — کانال Active/Preview، Fork، انتشار و قفل Published
 Parent Dependencies: ServiceHarness, IFormService
 */

using Nabz.Application.Interfaces;
using Nabz.Domain.Enums;
using Nabz.Infrastructure.Tests.Support;

namespace Nabz.Infrastructure.Tests.UseCases.Admin;

public sealed class UcAdm45_FormChannelVersioningTests
{
    private static async Task<(Guid FormId, Guid ItemId)> SeedDraftWithItemAsync(ServiceHarness h, Guid clinicId, string code = "CHAN_TEST")
    {
        var forms = h.CreateFormService();
        var summary = await forms.UpsertFormAsync(clinicId, null, code, "تست کانال", null, "{}");
        await forms.UpsertStructureAsync(summary.Id,
        [
            new FormSectionUpsert(null, "SEC1", "بخش", 1, null)
        ],
        [
            new FormItemUpsert(null, "SEC1", "Q1", "سوال", "text", true, 1, "[]", null, null, "{}")
        ]);
        var form = h.Store.Forms.Single(f => f.Id == summary.Id);
        return (summary.Id, form.Items.Single().Id);
    }

    [Fact]
    [Trait("UC", "UC-ADM-45")]
    public async Task UC_ADM_45_Fork_CreatesDraftNextVersion()
    {
        var h = new ServiceHarness();
        var clinicId = h.SeedClinic();
        var forms = h.CreateFormService();
        var (formId, _) = await SeedDraftWithItemAsync(h, clinicId);
        await forms.PublishFormAsync(formId, setActive: true);

        var fork = await forms.ForkFormAsync(formId);
        Assert.Equal(FormPublishStatus.Draft.ToString(), fork.Status, ignoreCase: true);
        Assert.Equal(2, fork.Version);
        Assert.True(fork.IsPreview);
        Assert.False(fork.IsActive);
    }

    [Fact]
    [Trait("UC", "UC-ADM-45")]
    public async Task UC_ADM_45_Publish_Active_ArchivesPreviousPublished()
    {
        var h = new ServiceHarness();
        var clinicId = h.SeedClinic();
        var forms = h.CreateFormService();
        var (v1Id, _) = await SeedDraftWithItemAsync(h, clinicId);
        await forms.PublishFormAsync(v1Id, setActive: true);

        var fork = await forms.ForkFormAsync(v1Id);
        await forms.PublishFormAsync(fork.Id, setActive: true);

        var v1 = h.Store.Forms.Single(f => f.Id == v1Id);
        Assert.Equal(FormPublishStatus.Archived, v1.Status);
        var activeList = await forms.ListStructuresAsync(clinicId, FormChannel.Active);
        Assert.Single(activeList);
        Assert.Equal(2, activeList[0].Version);
    }

    [Fact]
    [Trait("UC", "UC-ADM-45")]
    public async Task UC_ADM_45_SetChannel_Preview_DoesNotChangeActive()
    {
        var h = new ServiceHarness();
        var clinicId = h.SeedClinic();
        var forms = h.CreateFormService();
        var (activeId, _) = await SeedDraftWithItemAsync(h, clinicId, "PREV_TEST");
        await forms.PublishFormAsync(activeId, setActive: true);
        var fork = await forms.ForkFormAsync(activeId);

        await forms.SetChannelAsync(clinicId, "PREV_TEST", activeFormId: null, previewFormId: fork.Id);

        var ch = await forms.GetChannelAsync(clinicId, "PREV_TEST");
        Assert.NotNull(ch);
        Assert.Equal(activeId, ch!.ActiveFormId);
        Assert.Equal(fork.Id, ch.PreviewFormId);
        Assert.Equal(1, ch.ActiveVersion);
        Assert.Equal(2, ch.PreviewVersion);
    }

    [Fact]
    [Trait("UC", "UC-ADM-45")]
    public async Task UC_ADM_45_ListStructures_ActiveVsPreview()
    {
        var h = new ServiceHarness();
        var clinicId = h.SeedClinic();
        var forms = h.CreateFormService();
        var (activeId, _) = await SeedDraftWithItemAsync(h, clinicId, "LIST_CH");
        await forms.PublishFormAsync(activeId, setActive: true);
        var fork = await forms.ForkFormAsync(activeId);
        await forms.SetChannelAsync(clinicId, "LIST_CH", null, fork.Id);

        var active = await forms.ListStructuresAsync(clinicId, FormChannel.Active);
        var preview = await forms.ListStructuresAsync(clinicId, FormChannel.Preview);
        Assert.Single(active);
        Assert.Single(preview);
        Assert.Equal(1, active[0].Version);
        Assert.Equal(2, preview[0].Version);
        Assert.True(active[0].IsActive);
        Assert.True(preview[0].IsPreview);
    }

    [Fact]
    [Trait("UC", "UC-ADM-45")]
    public async Task UC_ADM_45_Nx_EditPublishedStructure_Throws()
    {
        var h = new ServiceHarness();
        var clinicId = h.SeedClinic();
        var forms = h.CreateFormService();
        var (formId, _) = await SeedDraftWithItemAsync(h, clinicId);
        await forms.PublishFormAsync(formId, setActive: true);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            forms.UpsertStructureAsync(formId,
                [new FormSectionUpsert(null, "SEC1", "بخش", 1, null)],
                [new FormItemUpsert(null, "SEC1", "Q2", "جدید", "text", false, 2, "[]", null, null, "{}")]));
    }
}