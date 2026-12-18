/*
 File: backend/tests/Nabz.Api.Tests/Smoke/ClinicalFormsSmokeTests.cs
 Description: SMK — Admin طراحی/انتشار بالینی؛ Specialist فقط draft؛ Specialist روی api/forms همچنان 403
 Parent Dependencies: NabzApiFactory
 */

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Nabz.Api.Tests.Support;

namespace Nabz.Api.Tests.Smoke;

public sealed class ClinicalFormsSmokeTests : IClassFixture<NabzApiFactory>
{
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    public ClinicalFormsSmokeTests(NabzApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    [Trait("UC", "UC-ADM-27")]
    [Trait("SMK", "SMK-API-ADM-27")]
    public async Task Admin_CreatePublish_ThenSpecialist_DraftClinical_ReturnsOk()
    {
        var adminToken = await LoginAsync("09120000001");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var clinic = await _client.GetFromJsonAsync<JsonElement>("/api/clinics/current", JsonOpts);
        var clinicId = clinic.GetProperty("id").GetGuid();

        var create = await _client.PostAsJsonAsync($"/api/clinical-forms/definitions?clinicId={clinicId}", new
        {
            formId = (Guid?)null,
            code = $"smoke_clin_{Guid.NewGuid():N}"[..16],
            title = "فرم دود بالینی",
            warningText = (string?)null,
            targetAudienceJson = "{}",
            sortOrder = 1
        });
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);
        var created = await create.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        var formId = created.GetProperty("id").GetGuid();

        var structure = await _client.PutAsJsonAsync($"/api/clinical-forms/definitions/{formId}/structure", new
        {
            sections = new[] { new { id = (Guid?)null, code = "S1", title = "بخش", sortOrder = 1, guideText = (string?)null } },
            items = new[]
            {
                new
                {
                    id = (Guid?)null,
                    sectionCode = "S1",
                    code = "SMOKE_Q1",
                    labelFa = "سؤال دود",
                    inputType = "text",
                    required = false,
                    sortOrder = 1,
                    visibilityRulesJson = "[]",
                    helpText = (string?)null,
                    selectOptionsJson = (string?)null,
                    codingJson = "{}"
                }
            }
        });
        Assert.Equal(HttpStatusCode.OK, structure.StatusCode);

        var publish = await _client.PostAsync($"/api/clinical-forms/definitions/{formId}/publish", null);
        Assert.Equal(HttpStatusCode.OK, publish.StatusCode);

        var specialistToken = await LoginAsync("09120000002");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", specialistToken);

        var search = await _client.GetAsync($"/api/patients/search?clinicId={clinicId}&take=5");
        search.EnsureSuccessStatusCode();
        var patients = await search.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.True(patients.GetArrayLength() >= 1);
        var patientId = patients[0].GetProperty("id").GetGuid();

        var visitRes = await _client.PostAsJsonAsync("/api/clinical-forms/visits", new { clinicId, patientId });
        Assert.Equal(HttpStatusCode.OK, visitRes.StatusCode);
        var visit = await visitRes.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        var visitId = visit.GetProperty("id").GetGuid();

        var draft = await _client.PostAsJsonAsync("/api/clinical-forms/responses", new
        {
            patientId,
            formId,
            visitId,
            status = "Draft",
            answers = new[]
            {
                new { itemCode = "SMOKE_Q1", valueCode = (string?)null, valueRaw = "ok", notes = (string?)null, skippedByRule = false }
            }
        });
        Assert.Equal(HttpStatusCode.OK, draft.StatusCode);
    }

    [Fact]
    [Trait("UC", "UC-SPC-07")]
    [Trait("SMK", "SMK-API-SPC-07")]
    public async Task Specialist_CreateDefinition_ReturnsForbidden()
    {
        var token = await LoginAsync("09120000002");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var clinic = await _client.GetFromJsonAsync<JsonElement>("/api/clinics/current", JsonOpts);
        var clinicId = clinic.GetProperty("id").GetGuid();

        var create = await _client.PostAsJsonAsync($"/api/clinical-forms/definitions?clinicId={clinicId}", new
        {
            formId = (Guid?)null,
            code = $"spc_forbid_{Guid.NewGuid():N}"[..16],
            title = "نباید ساخته شود",
            warningText = (string?)null,
            targetAudienceJson = "{}",
            sortOrder = 1
        });
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
    }

    [Fact]
    [Trait("UC", "UC-SPC-16")]
    [Trait("SMK", "SMK-API-SPC-16")]
    public async Task Specialist_CloseVisit_ReturnsOk()
    {
        var token = await LoginAsync("09120000002");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var clinic = await _client.GetFromJsonAsync<JsonElement>("/api/clinics/current", JsonOpts);
        var clinicId = clinic.GetProperty("id").GetGuid();
        var search = await _client.GetAsync($"/api/patients/search?clinicId={clinicId}&take=5");
        search.EnsureSuccessStatusCode();
        var patients = await search.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.True(patients.GetArrayLength() >= 1);
        var patientId = patients[0].GetProperty("id").GetGuid();

        var visitRes = await _client.PostAsJsonAsync("/api/clinical-forms/visits", new { clinicId, patientId });
        Assert.Equal(HttpStatusCode.OK, visitRes.StatusCode);
        var visit = await visitRes.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        var visitId = visit.GetProperty("id").GetGuid();

        var close = await _client.PostAsync($"/api/clinical-forms/visits/{visitId}/close", null);
        Assert.Equal(HttpStatusCode.OK, close.StatusCode);
        var closed = await close.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.True(closed.TryGetProperty("closedAt", out var ca) && ca.ValueKind != JsonValueKind.Null);
    }

    [Fact]
    [Trait("UC", "UC-OWN-03")]
    [Trait("SMK", "SMK-API-SPC-CLINICAL")]
    public async Task Specialist_StillForbidden_OnPreAdmitResponses()
    {
        var token = await LoginAsync("09120000002");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var res = await _client.PostAsJsonAsync("/api/forms/responses", new
        {
            patientId = Guid.NewGuid(),
            formId = Guid.NewGuid(),
            submit = false,
            answers = Array.Empty<object>()
        });
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    private async Task<string> LoginAsync(string mobile)
    {
        _client.DefaultRequestHeaders.Authorization = null;
        var req = await _client.PostAsJsonAsync("/api/auth/otp/request", new { mobile });
        req.EnsureSuccessStatusCode();
        var verify = await _client.PostAsJsonAsync("/api/auth/otp/verify", new
        {
            mobile,
            code = "12345",
            deviceLabel = "smoke-clinical",
            appSurface = "clinic_web"
        });
        verify.EnsureSuccessStatusCode();
        var body = await verify.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        return body.GetProperty("token").GetString()!;
    }
}
