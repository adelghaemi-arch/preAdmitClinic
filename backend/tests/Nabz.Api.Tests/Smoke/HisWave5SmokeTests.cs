/*
 File: backend/tests/Nabz.Api.Tests/Smoke/HisWave5SmokeTests.cs
 Description: UC-ADM-38 کاتالوگ؛ UC-ADM-39 نتایج seed؛ UC-SPC-23 attach؛ Owner 403
 Parent Dependencies: NabzApiFactory, SmokeOtp
 */

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Nabz.Api.Tests.Support;

namespace Nabz.Api.Tests.Smoke;

public sealed class HisWave5SmokeFactory : NabzApiFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("HisIntegration:SeedCatalog:0:Kind", "doctor");
        builder.UseSetting("HisIntegration:SeedCatalog:0:ExternalId", "D-SMOKE");
        builder.UseSetting("HisIntegration:SeedCatalog:0:Code", "12");
        builder.UseSetting("HisIntegration:SeedCatalog:0:Title", "پزشک اسموک");
        builder.UseSetting("HisIntegration:SeedCatalog:0:IsActive", "true");
        builder.UseSetting("HisIntegration:SeedCatalog:1:Kind", "service_group");
        builder.UseSetting("HisIntegration:SeedCatalog:1:ExternalId", "SG-SMOKE");
        builder.UseSetting("HisIntegration:SeedCatalog:1:Title", "گروه آزمایش اسموک");
        builder.UseSetting("HisIntegration:SeedCatalog:1:IsActive", "true");
        builder.UseSetting("HisIntegration:SeedReceptionResults:0:ExternalReceptionId", "9101");
        builder.UseSetting("HisIntegration:SeedReceptionResults:0:ExternalLineId", "L-SMOKE");
        builder.UseSetting("HisIntegration:SeedReceptionResults:0:Title", "CBC اسموک");
        builder.UseSetting("HisIntegration:SeedReceptionResults:0:StatusRaw", "done");
        builder.UseSetting("HisIntegration:SeedReceptionResults:0:ValueRaw", "12.1");
        // همان بیمه/پذیرش پرونده برای attach روی بیمار موجود
        builder.UseSetting("HisIntegration:SeedInsurances:0:ExternalId", "smoke-ins-w5");
        builder.UseSetting("HisIntegration:SeedInsurances:0:Title", "بیمه موج۵");
        builder.UseSetting("HisIntegration:SeedInsurances:0:IsActive", "true");
        builder.UseSetting("HisIntegration:SeedReceptions:0:InsuranceExternalId", "smoke-ins-w5");
        builder.UseSetting("HisIntegration:SeedReceptions:0:ReceptionId", "9101");
        builder.UseSetting("HisIntegration:SeedReceptions:0:NationalId", "0499370899");
        builder.UseSetting("HisIntegration:SeedReceptions:0:FirstName", "علی");
        builder.UseSetting("HisIntegration:SeedReceptions:0:LastName", "رضایی");
        builder.UseSetting("HisIntegration:SeedReceptions:0:ReceptionDate", "2025-06-15");
        builder.UseSetting("HisIntegration:SeedReceptions:0:IsCancel", "false");
    }
}

public sealed class HisWave5SmokeTests : IClassFixture<HisWave5SmokeFactory>
{
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    public HisWave5SmokeTests(HisWave5SmokeFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    [Trait("UC", "UC-ADM-38")]
    [Trait("SMK", "SMK-API-ADM-38")]
    public async Task Platform_SyncCatalog_Ok()
    {
        var token = await LoginAsync("09133752696");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var clinic = await _client.GetFromJsonAsync<JsonElement>("/api/clinics/current", JsonOpts);
        var clinicId = clinic.GetProperty("id").GetGuid();

        var sync = await _client.PostAsync($"/api/clinics/{clinicId}/his-catalog/sync", null);
        Assert.Equal(HttpStatusCode.OK, sync.StatusCode);
        var body = await sync.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.True(body.GetProperty("upserted").GetInt32() >= 2);

        var list = await _client.GetAsync($"/api/clinics/{clinicId}/his-catalog?kind=doctor");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        var items = await list.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.True(items.GetArrayLength() >= 1);
    }

    [Fact]
    [Trait("UC", "UC-ADM-38")]
    [Trait("SMK", "SMK-API-ADM-38-OWN-FORBIDDEN")]
    public async Task Owner_HisCatalog_Forbidden()
    {
        var token = await LoginAsync("09123458910", "0012345679");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var clinic = Guid.Parse("00000000-0000-0000-0000-000000000001");
        Assert.Equal(HttpStatusCode.Forbidden,
            (await _client.PostAsync($"/api/clinics/{clinic}/his-catalog/sync", null)).StatusCode);
    }

    [Fact]
    [Trait("UC", "UC-ADM-39")]
    [Trait("UC", "UC-SPC-23")]
    [Trait("SMK", "SMK-API-ADM-39")]
    [Trait("SMK", "SMK-API-SPC-23")]
    public async Task Specialist_AttachVisit_And_ResultsSeed_Ok()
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
                title = "قرارداد موج۵",
                organizationName = "سازمان",
                code = $"W5{Guid.NewGuid():N}"[..12]
            });
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);
        var contractId = (await create.Content.ReadFromJsonAsync<JsonElement>(JsonOpts)).GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.OK,
            (await _client.PutAsJsonAsync(
                $"/api/contracts/{contractId}/his-insurance",
                new { hisInsuranceExternalId = "smoke-ins-w5" })).StatusCode);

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

        Assert.Equal(HttpStatusCode.OK,
            (await _client.PostAsync(
                $"/api/clinics/{clinicId}/his-catalog/reception-results/sync?externalReceptionId=9101",
                null)).StatusCode);

        var specialistToken = await LoginAsync("09120000002");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", specialistToken);

        var visitRes = await _client.PostAsJsonAsync("/api/clinical-forms/visits", new { clinicId, patientId });
        Assert.Equal(HttpStatusCode.OK, visitRes.StatusCode);
        var visitId = (await visitRes.Content.ReadFromJsonAsync<JsonElement>(JsonOpts)).GetProperty("id").GetGuid();

        var attach = await _client.PutAsJsonAsync(
            $"/api/clinical-forms/visits/{visitId}/his-reception",
            new { externalHisReceptionId = "9101", hisInsuranceExternalId = "smoke-ins-w5" });
        Assert.Equal(HttpStatusCode.OK, attach.StatusCode);
        var attached = await attach.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.Equal("9101", attached.GetProperty("externalHisReceptionId").GetString());

        var results = await _client.GetAsync($"/api/patients/{patientId}/his-reception-results");
        Assert.Equal(HttpStatusCode.OK, results.StatusCode);
        var resultItems = await results.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.True(resultItems.GetArrayLength() >= 1);

        var ownerToken = await LoginAsync("09123458910", "0012345679");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ownerToken);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await _client.PutAsJsonAsync(
                $"/api/clinical-forms/visits/{visitId}/his-reception",
                new { externalHisReceptionId = "9101" })).StatusCode);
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
