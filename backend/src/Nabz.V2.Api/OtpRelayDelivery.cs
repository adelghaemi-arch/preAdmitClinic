/*
 File: backend/src/Nabz.V2.Api/OtpRelayDelivery.cs
 Description: Fail-closed HTTPS OTP relay; credentials and payload never logged or returned
 Parent Dependencies: Nabz.Application, .NET HTTP
*/
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Nabz.Application.V2;

public sealed class OtpRelayDelivery : IOtpDelivery, IDisposable
{
    private readonly Uri? endpoint;
    private readonly string? secret;
    private readonly HttpClient http = new(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(15) };
    public OtpRelayDelivery(string? url, string? bearer)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == "https" &&
            string.IsNullOrEmpty(u.UserInfo) && string.IsNullOrEmpty(u.Query) && string.IsNullOrEmpty(u.Fragment))
            endpoint = u;
        secret = bearer;
    }
    public bool IsConfigured => endpoint is not null && !string.IsNullOrWhiteSpace(secret);
    public async Task<bool> SendAsync(string registeredMobile, string code, CancellationToken ct)
    {
        if (!IsConfigured) return false;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secret);
            request.Content = JsonContent.Create(new { mobile = registeredMobile, code });
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException) { return false; }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return false; }
    }
    public void Dispose() => http.Dispose();
}
