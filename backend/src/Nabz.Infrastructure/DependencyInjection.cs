/*
 File: backend/src/Nabz.Infrastructure/DependencyInjection.cs
 Description: ثبت سرویس‌های دامنه، SMS، HIS source facade (SQL فقط‌خواندنی یا seed)
 Parent Dependencies: ClinicRoutingSmsSender, HisInsuranceSourceFacade, KavenegarTemplateSmsSender, ToubaSoapSmsSender
 */

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Nabz.Application.Abstractions;
using Nabz.Application.Interfaces;
using Nabz.Application.Options;
using Nabz.Infrastructure.Abuse;
using Nabz.Infrastructure.Integrations;
using Nabz.Infrastructure.Jobs;
using Nabz.Infrastructure.Pdf;
using Nabz.Infrastructure.Services;
using Nabz.Infrastructure.Sms;
using Nabz.Infrastructure.Storage;

namespace Nabz.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddNabzInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<AuthOptions>(configuration.GetSection(AuthOptions.SectionName));
        services.Configure<KavenegarOptions>(configuration.GetSection(KavenegarOptions.SectionName));
        services.Configure<FrontendUrlsOptions>(configuration.GetSection(FrontendUrlsOptions.SectionName));
        services.Configure<ApiAbuseOptions>(configuration.GetSection(ApiAbuseOptions.SectionName));
        services.Configure<PlaywrightPdfOptions>(configuration.GetSection(PlaywrightPdfOptions.SectionName));
        services.Configure<HisIntegrationOptions>(configuration.GetSection(HisIntegrationOptions.SectionName));

        services.AddHttpClient<KavenegarTemplateSmsSender>();
        services.AddSingleton<ToubaSoapSmsSender>();
        services.AddScoped<ISmsSender, ClinicRoutingSmsSender>();
        services.AddScoped<IClinicSmsDispatch, ClinicSmsDispatch>();

        services.AddSingleton<IApiAbuseMemoryStore, ApiAbuseMemoryStore>();
        services.AddScoped<IApiAbuseGuardService, ApiAbuseGuardService>();
        services.AddScoped<IStaffNoticeService, StaffNoticeService>();
        services.AddScoped<IClinicService, ClinicService>();
        services.AddScoped<IClinicStationService, ClinicStationService>();
        services.AddSingleton<IConfigurationHisConnection, ConfigurationHisConnection>();
        services.AddScoped<ConfigurableHisInsuranceSource>();
        services.AddScoped<SqlHisInsuranceSource>();
        services.AddScoped<IHisInsuranceSource, HisInsuranceSourceFacade>();
        services.AddScoped<IHisInsuranceService, HisInsuranceService>();
        services.AddScoped<IHisReceptionService, HisReceptionService>();
        services.AddScoped<IHisCatalogService, HisCatalogService>();
        services.AddScoped<IHisReceptionResultService, HisReceptionResultService>();
        services.AddScoped<IPacsStudyService, PacsStudyService>();
        services.AddScoped<IHisValueMapResolver, HisValueMapResolver>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IContractService, ContractService>();
        services.AddScoped<IContractScheduleService, ContractScheduleService>();
        services.AddScoped<IDayOfVisitService, DayOfVisitService>();
        services.AddScoped<ICompanionLinkService, CompanionLinkService>();
        services.AddScoped<IIntakePdfService, IntakePdfService>();
        services.AddSingleton<IBrowserPdfRenderer, PlaywrightBrowserPdfRenderer>();
        services.AddScoped<IPathwayService, PathwayService>();
        services.AddScoped<IPatientService, PatientService>();
        services.AddScoped<IChartReadModelQueue, HangfireChartReadModelQueue>();
        services.AddScoped<ChartReadModelJobs>();
        services.AddScoped<IFormService, FormService>();
        services.AddScoped<IClinicalFormService, ClinicalFormService>();
        services.AddScoped<IEvidenceService, EvidenceService>();
        services.AddScoped<IPlatformService, PlatformService>();
        services.AddScoped<ISmsCampaignTemplateService, SmsCampaignTemplateService>();
        services.AddScoped<IReportTemplateService, ReportTemplateService>();
        services.AddScoped<IReportExecutionService, ReportExecutionService>();
        services.AddScoped<IUserAdminService, UserAdminService>();
        services.AddSingleton<IFileStorage, LocalFileStorage>();
        return services;
    }
}
