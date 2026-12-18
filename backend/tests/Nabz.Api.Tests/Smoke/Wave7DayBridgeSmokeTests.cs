/*
 File: backend/tests/Nabz.Api.Tests/Smoke/Wave7DayBridgeSmokeTests.cs
 Description: موج ۷ — auto-distribute-all + day-visits queue/check-in/call
 Parent Dependencies: NabzApiFactory, SmokeOtp
 */

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Nabz.Api.Tests.Support;

namespace Nabz.Api.Tests.Smoke;

public sealed class Wave7DayBridgeSmokeTests : IClassFixture<NabzApiFactory>
{
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    public Wave7DayBridgeSmokeTests(NabzApiFactory factory) => _client = factory.CreateClient();

    [Fact]
    [Trait("UC", "UC-ADM-41")]
    [Trait("SMK", "SMK-API-W7-DIST")]
    public async Task Platform_AutoDistributeAll_Ok()
    {
        var token = await LoginAsync("09133752696");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var clinic = await _client.GetFromJsonAsync<JsonElement>("/api/clinics/current", JsonOpts);
        var clinicId = clinic.GetProperty("id").GetGuid();

        var create = await _client.PostAsJsonAsync(
            $"/api/contracts?clinicId={clinicId}",
            new { title = "قرارداد موج۷", organizationName = "سازمان", code = $"W7{Guid.NewGuid():N}"[..12] });
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);
        var contractId = (await create.Content.ReadFromJsonAsync<JsonElement>(JsonOpts)).GetProperty("id").GetGuid();

        var day = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3)).ToString("yyyy-MM-dd");
        Assert.Equal(HttpStatusCode.OK,
            (await _client.PutAsJsonAsync(
                $"/api/contracts/{contractId}/day-quotas",
                new { date = day, totalCap = 5, genderFilter = "همه", fillFormula = "age_desc" })).StatusCode);

        var dist = await _client.PostAsync(
            $"/api/contracts/{contractId}/day-quotas/auto-distribute-all", null);
        Assert.Equal(HttpStatusCode.OK, dist.StatusCode);
    }

    [Fact]
    [Trait("UC", "UC-SPC-24")]
    [Trait("SMK", "SMK-API-W7-QUEUE")]
    public async Task Specialist_DayQueue_EmptyOk()
    {
        var token = await LoginAsync("09120000002");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var clinic = await _client.GetFromJsonAsync<JsonElement>("/api/clinics/current", JsonOpts);
        var clinicId = clinic.GetProperty("id").GetGuid();
        var q = await _client.GetAsync($"/api/day-visits/queue?clinicId={clinicId}&roomCode=PULMO");
        Assert.Equal(HttpStatusCode.OK, q.StatusCode);
    }

    private async Task<string> LoginAsync(string mobile, string? nationalId = null)
    {
        _client.DefaultRequestHeaders.Authorization = null;
        var req = await _client.PostAsJsonAsync("/api/auth/otp/request", new { mobile });
        req.EnsureSuccessStatusCode();
        var verify = await _client.PostAsJsonAsync("/api/auth/otp/verify", new
        {
            mobile,
            code = SmokeOtp.CodeFor(mobile),
            deviceLabel = "smoke",
            appSurface = "clinic_web"
        });
        verify.EnsureSuccessStatusCode();
        var body = await verify.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        var token = body.GetProperty("token").GetString()!;
        var needsSelection = body.TryGetProperty("needsSelection", out var ns) && ns.GetBoolean();
        if (!needsSelection) return token;

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var nid = nationalId
                  ?? body.GetProperty("candidates").EnumerateArray().First().GetProperty("nationalId").GetString()!;
        var select = await _client.PostAsJsonAsync("/api/auth/otp/select", new { nationalId = nid });
        select.EnsureSuccessStatusCode();
        var selectBody = await select.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        return selectBody.TryGetProperty("token", out var t) && t.ValueKind == JsonValueKind.String
            ? t.GetString()!
            : token;
    }
}
