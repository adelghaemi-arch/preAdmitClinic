/*
 File: backend/tests/Nabz.Api.Tests/Smoke/HisWave6SmokeTests.cs
 Description: UC-ADM-40 سقف؛ UC-ADM-41 پین؛ Owner 403؛ SMK day-bridge
 Parent Dependencies: NabzApiFactory, SmokeOtp
 */

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Nabz.Api.Tests.Support;

namespace Nabz.Api.Tests.Smoke;

public sealed class HisWave6SmokeTests : IClassFixture<NabzApiFactory>
{
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    public HisWave6SmokeTests(NabzApiFactory factory) => _client = factory.CreateClient();

    [Fact]
    [Trait("UC", "UC-ADM-40")]
    [Trait("SMK", "SMK-API-ADM-40")]
    public async Task Platform_UpsertDayQuota_And_OwnerForbidden()
    {
        var token = await LoginAsync("09133752696");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var clinic = await _client.GetFromJsonAsync<JsonElement>("/api/clinics/current", JsonOpts);
        var clinicId = clinic.GetProperty("id").GetGuid();

        var create = await _client.PostAsJsonAsync(
            $"/api/contracts?clinicId={clinicId}",
            new { title = "قرارداد موج۶", organizationName = "سازمان", code = $"W6{Guid.NewGuid():N}"[..12] });
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);
        var contractId = (await create.Content.ReadFromJsonAsync<JsonElement>(JsonOpts)).GetProperty("id").GetGuid();

        var upsert = await _client.PutAsJsonAsync(
            $"/api/contracts/{contractId}/day-quotas",
            new { date = "2026-08-01", totalCap = 15, genderFilter = "همه", fillFormula = "age_desc" });
        Assert.Equal(HttpStatusCode.OK, upsert.StatusCode);

        var list = await _client.GetAsync($"/api/contracts/{contractId}/day-quotas");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        var items = await list.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.True(items.GetArrayLength() >= 1);

        var ownerToken = await LoginAsync("09123458910", "0012345679");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ownerToken);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await _client.PutAsJsonAsync(
                $"/api/contracts/{contractId}/day-quotas",
                new { date = "2026-08-02", totalCap = 5 })).StatusCode);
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
