/*
 File: backend/tests/Nabz.Api.Tests/Smoke/HisReconciliationSmokeTests.cs
 Description: UC-ADM-35 — Platform⊇Admin روی his-reconciliation؛ Owner 403؛ sync seed بدون 403
 Parent Dependencies: NabzApiFactory, SmokeOtp
 */

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Nabz.Api.Tests.Support;

namespace Nabz.Api.Tests.Smoke;

/// <summary>Factory با seed بیمه/بیمار HIS تا مسیر link→sync→recon بدون DB بیمارستان کار کند.</summary>
public sealed class HisReconSmokeFactory : NabzApiFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("HisIntegration:SeedInsurances:0:ExternalId", "smoke-ins-101");
        builder.UseSetting("HisIntegration:SeedInsurances:0:Code", "SMOKE");
        builder.UseSetting("HisIntegration:SeedInsurances:0:Title", "بیمه تست اسموک");
        builder.UseSetting("HisIntegration:SeedInsurances:0:IsActive", "true");
        builder.UseSetting("HisIntegration:SeedPatients:0:InsuranceExternalId", "smoke-ins-101");
        builder.UseSetting("HisIntegration:SeedPatients:0:ExternalId", "P-SMOKE-1");
        builder.UseSetting("HisIntegration:SeedPatients:0:NationalId", "0499370899");
        builder.UseSetting("HisIntegration:SeedPatients:0:FirstName", "علی");
        builder.UseSetting("HisIntegration:SeedPatients:0:LastName", "رضایی");
        builder.UseSetting("HisIntegration:SeedPatients:0:Phone", "09121234567");
        builder.UseSetting("HisIntegration:SeedPatients:0:Gender", "مرد");
        builder.UseSetting("HisIntegration:SeedPatients:0:IsActive", "true");
    }
}

public sealed class HisReconciliationSmokeTests : IClassFixture<HisReconSmokeFactory>
{
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    public HisReconciliationSmokeTests(HisReconSmokeFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    [Trait("UC", "UC-ADM-35")]
    [Trait("SMK", "SMK-API-ADM-35")]
    public async Task Platform_LinkSync_HisReconciliation_Ok()
    {
        var token = await LoginAsync("09133752696");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var clinic = await _client.GetFromJsonAsync<JsonElement>("/api/clinics/current", JsonOpts);
        var clinicId = clinic.GetProperty("id").GetGuid();

        var syncIns = await _client.PostAsync($"/api/clinics/{clinicId}/his-insurances/sync", null);
        Assert.Equal(HttpStatusCode.OK, syncIns.StatusCode);

        var create = await _client.PostAsJsonAsync(
            $"/api/contracts?clinicId={clinicId}",
            new
            {
                title = "قرارداد اسموک HIS",
                organizationName = "سازمان اسموک",
                code = $"SMK{Guid.NewGuid():N}"[..12]
            });
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);
        var created = await create.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        var contractId = created.GetProperty("id").GetGuid();

        var link = await _client.PutAsJsonAsync(
            $"/api/contracts/{contractId}/his-insurance",
            new { hisInsuranceExternalId = "smoke-ins-101" });
        Assert.Equal(HttpStatusCode.OK, link.StatusCode);

        var syncPatients = await _client.PostAsync(
            $"/api/contracts/{contractId}/members/sync-from-his-insurance", null);
        Assert.Equal(HttpStatusCode.OK, syncPatients.StatusCode);

        var recon = await _client.GetAsync($"/api/contracts/{contractId}/his-reconciliation");
        Assert.Equal(HttpStatusCode.OK, recon.StatusCode);
        var body = await recon.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.True(body.TryGetProperty("matchedCount", out _));
        Assert.True(body.TryGetProperty("hisOnlyCount", out _));
        Assert.True(body.TryGetProperty("rosterOnlyCount", out _));
        Assert.True(body.TryGetProperty("invalidCount", out _));
    }

    [Fact]
    [Trait("UC", "UC-ADM-35")]
    [Trait("SMK", "SMK-API-ADM-35-OWN-FORBIDDEN")]
    public async Task Owner_HisReconciliation_Forbidden()
    {
        var token = await LoginAsync("09123458910", "0012345679");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var recon = await _client.GetAsync(
            $"/api/contracts/{Guid.Parse("00000000-0000-0000-0000-000000000001")}/his-reconciliation");
        Assert.Equal(HttpStatusCode.Forbidden, recon.StatusCode);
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
        if (!needsSelection)
            return token;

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
