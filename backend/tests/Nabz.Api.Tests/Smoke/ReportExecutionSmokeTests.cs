/*
 File: backend/tests/Nabz.Api.Tests/Smoke/ReportExecutionSmokeTests.cs
 Description: SMK — Specialist اجرای قالب Published (emr-basic seed)
 Parent Dependencies: NabzApiFactory
 */

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Nabz.Api.Tests.Support;

namespace Nabz.Api.Tests.Smoke;

public sealed class ReportExecutionSmokeTests : IClassFixture<NabzApiFactory>
{
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    public ReportExecutionSmokeTests(NabzApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    [Trait("UC", "UC-SPC-14")]
    [Trait("SMK", "SMK-API-SPC-14")]
    public async Task Specialist_ExecutePublishedTemplate_ReturnsOk()
    {
        var token = await LoginAsync("09120000002");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var clinic = await _client.GetFromJsonAsync<JsonElement>("/api/clinics/current", JsonOpts);
        var clinicId = clinic.GetProperty("id").GetGuid();

        var templates = await _client.GetFromJsonAsync<JsonElement>(
            $"/api/report-templates?clinicId={clinicId}&publishedOnly=true", JsonOpts);
        Assert.True(templates.GetArrayLength() >= 1);
        // قالب seed پایدار — نه templates[0] که با ترتیب عنوان جابه‌جا می‌شود
        Guid? templateId = null;
        foreach (var t in templates.EnumerateArray())
        {
            if (string.Equals(t.GetProperty("code").GetString(), "emr-basic", StringComparison.OrdinalIgnoreCase))
            {
                templateId = t.GetProperty("id").GetGuid();
                break;
            }
        }
        Assert.True(templateId.HasValue, "قالب seed با code=emr-basic یافت نشد.");

        var search = await _client.GetAsync($"/api/patients/search?clinicId={clinicId}&take=5");
        search.EnsureSuccessStatusCode();
        var patients = await search.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.True(patients.GetArrayLength() >= 1);
        var patientId = patients[0].GetProperty("id").GetGuid();

        var exec = await _client.PostAsJsonAsync(
            $"/api/report-executions?clinicId={clinicId}",
            new { templateId = templateId!.Value, patientId });        Assert.Equal(HttpStatusCode.OK, exec.StatusCode);
        var model = await exec.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.True(model.TryGetProperty("blocks", out var blocks) && blocks.GetArrayLength() >= 1);
        Assert.Equal(patientId, model.GetProperty("patientId").GetGuid());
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
            deviceLabel = "smoke-report",
            appSurface = "clinic_web"
        });
        verify.EnsureSuccessStatusCode();
        var body = await verify.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        return body.GetProperty("token").GetString()!;
    }
}
