/*
 File: backend/tests/Nabz.Api.Tests/Smoke/Wave9CompanionOpsSmokeTests.cs
 Description: UC-CMP-02 لینک؛ UC-CMP-07 چک‌این همراه manage
 Parent Dependencies: NabzApiFactory, SmokeOtp
 */

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Nabz.Api.Tests.Support;

namespace Nabz.Api.Tests.Smoke;

public sealed class Wave9CompanionOpsSmokeTests : IClassFixture<NabzApiFactory>
{
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    public Wave9CompanionOpsSmokeTests(NabzApiFactory factory) => _client = factory.CreateClient();

    [Fact]
    [Trait("UC", "UC-CMP-02")]
    [Trait("UC", "UC-CMP-07")]
    [Trait("SMK", "SMK-API-W9-CMP")]
    public async Task Owner_SelfLink_And_Companion_Manage_CheckIn()
    {
        // مالک پرونده seed
        var ownerToken = await LoginAsync("09123458910", "0012345679");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ownerToken);

        var mine = await _client.GetFromJsonAsync<JsonElement>("/api/patients/mine/intake-snapshot", JsonOpts);
        var patient = mine.GetProperty("patient");
        var patientId = patient.GetProperty("id").GetGuid();
        var qr = patient.TryGetProperty("qrToken", out var qrEl) ? qrEl.GetString() : null;
        Assert.False(string.IsNullOrWhiteSpace(qr));
        var nid = patient.GetProperty("nationalId").GetString();

        // لینک self برای مالک
        var selfLink = await _client.PostAsJsonAsync("/api/companion-links", new
        {
            qrToken = qr,
            nationalId = nid,
            relationship = "self",
            permission = "manage"
        });
        // ممکن است قبلاً لینک شده باشد
        Assert.True(selfLink.StatusCode is HttpStatusCode.OK or HttpStatusCode.BadRequest);

        var list = await _client.GetFromJsonAsync<JsonElement>("/api/companion-links/mine", JsonOpts);
        Assert.True(list.GetArrayLength() >= 1);

        // itinerary امروز برای چک‌این
        var clinic = await _client.GetFromJsonAsync<JsonElement>("/api/clinics/current", JsonOpts);
        var clinicId = clinic.GetProperty("id").GetGuid();
        // ensure از قرارداد — در صورت نبود، از day-visits خالی OK
        var stationsRes = await _client.GetAsync($"/api/day-visits/patients/{patientId}");
        Assert.Equal(HttpStatusCode.OK, stationsRes.StatusCode);
        var stations = await stationsRes.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        if (stations.GetArrayLength() == 0)
        {
            // بدون ایستگاه، فقط لینک را تأیید کردیم
            return;
        }

        var waiting = stations.EnumerateArray()
            .FirstOrDefault(s => s.GetProperty("status").GetString() is "waiting" or "pending");
        if (waiting.ValueKind == JsonValueKind.Undefined) return;

        var stationId = waiting.GetProperty("id").GetGuid();
        var checkin = await _client.PostAsync($"/api/day-visits/stations/{stationId}/check-in", null);
        Assert.Equal(HttpStatusCode.OK, checkin.StatusCode);
        _ = clinicId;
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
