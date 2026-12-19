/*
 File: backend/src/Nabz.V2.Api/Program.cs
 Description: Isolated V2 API startup, no automatic schema or data changes
 Parent Dependencies: Nabz.Application, Nabz.Infrastructure, Nabz.Database.EF.Sql
*/
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication;
using System.Threading.RateLimiting;
using Nabz.Application.V2;
using Nabz.Database.EF.Sql.V2;
using Nabz.Infrastructure.V2;
using Nabz.Domain.V2;

var builder = WebApplication.CreateBuilder(args);
// Framework/provider diagnostics can contain URLs, SQL errors or identifiers.
builder.Logging.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.None);
builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.None);
var cs = builder.Configuration.GetConnectionString("PreAdmitV2");
if (string.IsNullOrWhiteSpace(cs)) throw new InvalidOperationException("ConnectionStrings:PreAdmitV2 must point to a separately initialized V2 database.");
builder.Services.AddV2Database(cs);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IAccessService, AccessService>();
builder.Services.AddScoped<IAccountAccessService, AccountAccessService>();
builder.Services.AddSingleton(new AuthenticationCrypto(builder.Configuration["V2Auth:OtpPepper"]));
builder.Services.AddSingleton<IOtpDelivery>(_ => new OtpRelayDelivery(builder.Configuration["V2Auth:RelayUrl"], builder.Configuration["V2Auth:RelayBearer"]));
builder.Services.AddScoped<Nabz.Application.V2.IAuthenticationService, Nabz.Infrastructure.V2.AuthenticationService>();
builder.Services.AddScoped<IIdentityCareService, IdentityCareService>();
builder.Services.AddScoped<IRecordSelectionService, RecordSelectionService>();
builder.Services.AddScoped<IWorkflowService, WorkflowService>();
builder.Services.AddScoped<IAttendanceService, AttendanceService>();
        builder.Services.AddScoped<IAppointmentService, AppointmentService>();
    builder.Services.AddScoped<IOperationsService, OperationsService>();
builder.Services.AddScoped<IClinicalRecordService, ClinicalRecordService>();
builder.Services.AddScoped<CommandExecution>();
builder.Services.AddAuthentication("V2Session").AddScheme<AuthenticationSchemeOptions, SessionAuthenticationHandler>("V2Session", _ => {});
builder.Services.AddAuthorization();
builder.Services.AddControllers().AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
builder.Services.AddProblemDetails();
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("login", ctx => RateLimitPartition.GetFixedWindowLimiter(ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ =>
        new FixedWindowRateLimiterOptions { PermitLimit = 12, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
        RateLimitPartition.GetFixedWindowLimiter(ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ =>
            new FixedWindowRateLimiterOptions { PermitLimit = 120, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});
var app = builder.Build();
app.Use(async (context, next) =>
{
    context.Response.Headers.CacheControl = "no-store";
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    try { await next(); }
    catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested) { }
    catch (Exception exception)
    {
        if (context.Response.HasStarted) { context.Abort(); return; }
        context.Response.Clear();
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers["X-Content-Type-Options"] = "nosniff";
        var (status, code) = exception switch
        {
            AuthenticationRejectedException => (401, "authentication_rejected"),
            AuthenticationLimitedException => (429, "authentication_limited"),
            AuthenticationUnavailableException => (503, "authentication_unavailable"),
            DomainRuleException d => (422, d.Code),
            ConflictException c => (409, c.Code),
            AccessDeniedException => (403, "access_denied"),
            ResourceNotFoundException => (404, "resource_not_found"),
            _ => (500, "internal_error")
        };
        app.Logger.LogWarning("V2 request failed: {Code} {Status} trace {TraceId}", code, status, context.TraceIdentifier);
        await Results.Problem(statusCode: status, title: code, extensions: new Dictionary<string, object?> { ["traceId"] = context.TraceIdentifier }).ExecuteAsync(context);
    }
});
if (!app.Environment.IsDevelopment()) app.UseHsts();
app.UseHttpsRedirection();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/health/live", () => Results.Ok(new { status = "live" })).AllowAnonymous();
app.Run();
