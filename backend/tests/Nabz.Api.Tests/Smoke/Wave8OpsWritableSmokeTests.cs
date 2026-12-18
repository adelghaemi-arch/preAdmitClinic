/*
 File: backend/tests/Nabz.Api.Tests/Smoke/Wave8OpsWritableSmokeTests.cs
 Description: UC-RCP-03/05/07 — checkin-new / reorder / assign؛ Owner 403
 Parent Dependencies: NabzApiFactory, SmokeOtp
 */

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Nabz.Api.Tests.Support;

namespace Nabz.Api.Tests.Smoke;

public sealed class Wave8OpsWritableSmokeTests : IClassFixture<NabzApiFactory>
{
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    public Wave8OpsWritableSmokeTests(NabzApiFactory factory) => _client = factory.CreateClient();

    [Fact]
    [Trait("UC", "UC-RCP-03")]
    [Trait("UC", "UC-RCP-05")]
    [Trait("UC", "UC-RCP-07")]
    [Trait("SMK", "SMK-API-W8-OPS")]
    public async Task Platform_CheckIn_Reorder_Assign_And_OwnerForbidden()
    {
        var token = await LoginAsync("09133752696");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var clinic = await _client.GetFromJsonAsync<JsonElement>("/api/clinics/current", JsonOpts);
        var clinicId = clinic.GetProperty("id").GetGuid();

        var create = await _client.PostAsJsonAsync(
            $"/api/contracts?clinicId={clinicId}",
            new { title = "قرارداد موج۸", organizationName = "سازمان", code = $"W8{Guid.NewGuid():N}"[..12] });
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);
        var contractId = (await create.Content.ReadFromJsonAsync<JsonElement>(JsonOpts)).GetProperty("id").GetGuid();

        const string nid = "8000000008";
        var import = await _client.PostAsJsonAsync(
            $"/api/contracts/{contractId}/members/import",
            new[]
            {
                new
                {
                    firstName = "رضا",
                    lastName = "پذیرش‌نیک",
                    nationalId = nid,
                    phone = "09128880008",
                    birthDate = (string?)null,
                    gender = "مرد",
                    maritalStatus = (string?)null,
                    department = (string?)null,
                    jobCategory = (string?)null,
                    personnelCode = (string?)null
                }
            });
        Assert.Equal(HttpStatusCode.OK, import.StatusCode);

        var checkin = await _client.PostAsJsonAsync("/api/ops/checkin-new", new
        {
            clinicId,
            nationalId = nid,
            gender = "مرد",
            stationCodes = new[] { "LAB", "ECG" },
            firstName = "رضا",
            lastName = "پذیرش‌نیک"
        });
        Assert.Equal(HttpStatusCode.OK, checkin.StatusCode);
        var checkinBody = await checkin.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        var patientId = checkinBody.GetProperty("patientId").GetGuid();
        Assert.False(string.IsNullOrWhiteSpace(checkinBody.GetProperty("qrToken").GetString()));
        var stations = checkinBody.GetProperty("stations").EnumerateArray().ToList();
        Assert.Equal(2, stations.Count);

        var reversed = stations.Select(s => s.GetProperty("id").GetGuid()).Reverse().ToList();
        var reorder = await _client.PostAsJsonAsync(
            $"/api/ops/patients/{patientId}/reorder-stations",
            new { orderedStationIds = reversed });
        Assert.Equal(HttpStatusCode.OK, reorder.StatusCode);
        var reordered = (await reorder.Content.ReadFromJsonAsync<JsonElement>(JsonOpts)).EnumerateArray().ToList();
        Assert.Equal(reversed[0], reordered[0].GetProperty("id").GetGuid());

        var assign = await _client.PostAsJsonAsync(
            $"/api/ops/patients/{patientId}/assign-doctor-room",
            new { roomCode = "PULMO", titleFa = "ریه" });
        Assert.Equal(HttpStatusCode.OK, assign.StatusCode);
        var assigned = await assign.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.Equal("PULMO", assigned.GetProperty("roomCode").GetString());
        Assert.Equal("waiting", assigned.GetProperty("status").GetString());

        var ownerToken = await LoginAsync("09123458910", "0012345679");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ownerToken);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await _client.PostAsJsonAsync("/api/ops/checkin-new", new
            {
                clinicId,
                nationalId = nid,
                gender = "مرد",
                stationCodes = new[] { "LAB" }
            })).StatusCode);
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
