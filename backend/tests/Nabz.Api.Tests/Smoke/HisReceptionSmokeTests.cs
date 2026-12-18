/*
 File: backend/tests/Nabz.Api.Tests/Smoke/HisReceptionSmokeTests.cs
 Description: UC-ADM-36 sync/list؛ UC-SPC-22/ADM-37 patient his-receptions؛ Owner 403
 Parent Dependencies: NabzApiFactory, SmokeOtp
 */

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Nabz.Api.Tests.Support;

namespace Nabz.Api.Tests.Smoke;

public sealed class HisReceptionSmokeFactory : NabzApiFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("HisIntegration:SeedInsurances:0:ExternalId", "smoke-ins-rx");
        builder.UseSetting("HisIntegration:SeedInsurances:0:Title", "بیمه مراجعات اسموک");
        builder.UseSetting("HisIntegration:SeedInsurances:0:IsActive", "true");
        builder.UseSetting("HisIntegration:SeedReceptions:0:InsuranceExternalId", "smoke-ins-rx");
        builder.UseSetting("HisIntegration:SeedReceptions:0:ReceptionId", "9001");
        builder.UseSetting("HisIntegration:SeedReceptions:0:NationalId", "0499370899");
        builder.UseSetting("HisIntegration:SeedReceptions:0:FirstName", "علی");
        builder.UseSetting("HisIntegration:SeedReceptions:0:LastName", "رضایی");
        builder.UseSetting("HisIntegration:SeedReceptions:0:ReceptionDate", "2025-06-15");
        builder.UseSetting("HisIntegration:SeedReceptions:0:IsCancel", "false");
        builder.UseSetting("HisIntegration:SeedReceptions:1:InsuranceExternalId", "smoke-ins-rx");
        builder.UseSetting("HisIntegration:SeedReceptions:1:ReceptionId", "9002");
        builder.UseSetting("HisIntegration:SeedReceptions:1:NationalId", "0499370899");
        builder.UseSetting("HisIntegration:SeedReceptions:1:FirstName", "علی");
        builder.UseSetting("HisIntegration:SeedReceptions:1:LastName", "رضایی");
        builder.UseSetting("HisIntegration:SeedReceptions:1:ReceptionDate", "2025-11-01");
        builder.UseSetting("HisIntegration:SeedReceptions:1:IsCancel", "false");
        // بیمه جدا برای تست پرونده — یکتایی Active per ExternalId
        builder.UseSetting("HisIntegration:SeedInsurances:1:ExternalId", "smoke-ins-chart");
        builder.UseSetting("HisIntegration:SeedInsurances:1:Title", "بیمه پرونده اسموک");
        builder.UseSetting("HisIntegration:SeedInsurances:1:IsActive", "true");
        builder.UseSetting("HisIntegration:SeedReceptions:2:InsuranceExternalId", "smoke-ins-chart");
        builder.UseSetting("HisIntegration:SeedReceptions:2:ReceptionId", "9101");
        builder.UseSetting("HisIntegration:SeedReceptions:2:NationalId", "0499370899");
        builder.UseSetting("HisIntegration:SeedReceptions:2:FirstName", "علی");
        builder.UseSetting("HisIntegration:SeedReceptions:2:LastName", "رضایی");
        builder.UseSetting("HisIntegration:SeedReceptions:2:ReceptionDate", "2025-06-15");
        builder.UseSetting("HisIntegration:SeedReceptions:2:IsCancel", "false");
        builder.UseSetting("HisIntegration:SeedReceptions:3:InsuranceExternalId", "smoke-ins-chart");
        builder.UseSetting("HisIntegration:SeedReceptions:3:ReceptionId", "9102");
        builder.UseSetting("HisIntegration:SeedReceptions:3:NationalId", "0499370899");
        builder.UseSetting("HisIntegration:SeedReceptions:3:FirstName", "علی");
        builder.UseSetting("HisIntegration:SeedReceptions:3:LastName", "رضایی");
        builder.UseSetting("HisIntegration:SeedReceptions:3:ReceptionDate", "2025-11-01");
        builder.UseSetting("HisIntegration:SeedReceptions:3:IsCancel", "false");
    }
}

public sealed class HisReceptionSmokeTests : IClassFixture<HisReceptionSmokeFactory>
{
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    public HisReceptionSmokeTests(HisReceptionSmokeFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    [Trait("UC", "UC-ADM-36")]
    [Trait("SMK", "SMK-API-ADM-36")]
    public async Task Platform_SyncAndList_HisReceptions_Ok()
    {
        var token = await LoginAsync("09133752696");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var clinic = await _client.GetFromJsonAsync<JsonElement>("/api/clinics/current", JsonOpts);
        var clinicId = clinic.GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.OK,
            (await _client.PostAsync($"/api/clinics/{clinicId}/his-insurances/sync", null)).StatusCode);

        var create = await _client.PostAsJsonAsync(
            $"/api/contracts?clinicId={clinicId}",
            new
            {
                title = "قرارداد مراجعات",
                organizationName = "سازمان",
                code = $"RX{Guid.NewGuid():N}"[..12]
            });
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);
        var contractId = (await create.Content.ReadFromJsonAsync<JsonElement>(JsonOpts)).GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.OK,
            (await _client.PutAsJsonAsync(
                $"/api/contracts/{contractId}/his-insurance",
                new { hisInsuranceExternalId = "smoke-ins-rx" })).StatusCode);

        var sync = await _client.PostAsync(
            $"/api/contracts/{contractId}/his-receptions/sync?from=2025-01-01", null);
        Assert.Equal(HttpStatusCode.OK, sync.StatusCode);
        var syncBody = await sync.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.True(syncBody.GetProperty("upserted").GetInt32() >= 2);

        var list = await _client.GetAsync($"/api/contracts/{contractId}/his-receptions?from=2025-01-01");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        var items = await list.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.True(items.GetArrayLength() >= 2);
    }

    [Fact]
    [Trait("UC", "UC-ADM-36")]
    [Trait("SMK", "SMK-API-ADM-36-OWN-FORBIDDEN")]
    public async Task Owner_HisReceptions_Forbidden()
    {
        var token = await LoginAsync("09123458910", "0012345679");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var sync = await _client.PostAsync(
            $"/api/contracts/{Guid.Parse("00000000-0000-0000-0000-000000000001")}/his-receptions/sync", null);
        Assert.Equal(HttpStatusCode.Forbidden, sync.StatusCode);
    }

    [Fact]
    [Trait("UC", "UC-SPC-22")]
    [Trait("UC", "UC-ADM-37")]
    [Trait("SMK", "SMK-API-SPC-22")]
    [Trait("SMK", "SMK-API-ADM-37")]
    public async Task Specialist_ListPatientHisReceptions_AfterSyncAndAdmit_Ok()
    {
        var platformToken = await LoginAsync("09133752696");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", platformToken);

        var clinic = await _client.GetFromJsonAsync<JsonElement>("/api/clinics/current", JsonOpts);
        var clinicId = clinic.GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.OK,
            (await _client.PostAsync($"/api/clinics/{clinicId}/his-insurances/sync", null)).StatusCode);

        var create = await _client.PostAsJsonAsync(
            $"/api/contracts?clinicId={clinicId}",
            new
            {
                title = "قرارداد پرونده HIS",
                organizationName = "سازمان",
                code = $"PX{Guid.NewGuid():N}"[..12]
            });
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);
        var contractId = (await create.Content.ReadFromJsonAsync<JsonElement>(JsonOpts)).GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.OK,
            (await _client.PutAsJsonAsync(
                $"/api/contracts/{contractId}/his-insurance",
                new { hisInsuranceExternalId = "smoke-ins-chart" })).StatusCode);

        var import = await _client.PostAsJsonAsync(
            $"/api/contracts/{contractId}/members/import",
            new[]
            {
                new
                {
                    firstName = "علی",
                    lastName = "رضایی",
                    nationalId = "0499370899",
                    phone = "09121234567",
                    birthDate = (string?)null,
                    gender = "مرد",
                    maritalStatus = (string?)null,
                    department = (string?)null,
                    jobCategory = (string?)null,
                    personnelCode = (string?)null
                }
            });
        Assert.Equal(HttpStatusCode.OK, import.StatusCode);

        var members = await _client.GetFromJsonAsync<JsonElement>(
            $"/api/contracts/{contractId}/members?page=1&pageSize=20", JsonOpts);
        var memberItems = members.TryGetProperty("items", out var itemsProp) && itemsProp.ValueKind == JsonValueKind.Array
            ? itemsProp
            : members;
        var memberId = memberItems.EnumerateArray().First().GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.OK,
            (await _client.PostAsync(
                $"/api/contracts/{contractId}/his-receptions/sync?from=2025-01-01", null)).StatusCode);

        var admit = await _client.PostAsync($"/api/contracts/members/{memberId}/admit", null);
        Assert.Equal(HttpStatusCode.OK, admit.StatusCode);
        var patientId = (await admit.Content.ReadFromJsonAsync<JsonElement>(JsonOpts)).GetProperty("id").GetGuid();

        var specialistToken = await LoginAsync("09120000002");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", specialistToken);

        var list = await _client.GetAsync($"/api/patients/{patientId}/his-receptions");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        var items = await list.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.True(items.GetArrayLength() >= 2);

        var ownerToken = await LoginAsync("09123458910", "0012345679");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ownerToken);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await _client.GetAsync($"/api/patients/{patientId}/his-receptions")).StatusCode);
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
