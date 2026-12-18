/*
 File: backend/src/Nabz.Database.EF.Sql/NabzDbContext.cs
 Description: DbContext دامنهٔ v1 نفس — تنها محل مجاز EF
 Parent Dependencies: Nabz.Domain
 */

using Microsoft.EntityFrameworkCore;
using Nabz.Domain.Common;
using Nabz.Domain.Entities;

namespace Nabz.Database.EF.Sql;

public class NabzDbContext : DbContext
{
    public NabzDbContext(DbContextOptions<NabzDbContext> options) : base(options) { }

    public DbSet<Person> Persons => Set<Person>();
    public DbSet<User> Users => Set<User>();
    public DbSet<UserRoleAssignment> UserRoleAssignments => Set<UserRoleAssignment>();
    public DbSet<OtpChallenge> OtpChallenges => Set<OtpChallenge>();
    public DbSet<AuthSession> AuthSessions => Set<AuthSession>();
    public DbSet<MultiSessionAlert> MultiSessionAlerts => Set<MultiSessionAlert>();
    public DbSet<Clinic> Clinics => Set<Clinic>();
    public DbSet<ClinicStation> ClinicStations => Set<ClinicStation>();
    public DbSet<HisInsurance> HisInsurances => Set<HisInsurance>();
    public DbSet<HisExternalValueMap> HisExternalValueMaps => Set<HisExternalValueMap>();
    public DbSet<HisPatientStaging> HisPatientStagings => Set<HisPatientStaging>();
    public DbSet<HisReception> HisReceptions => Set<HisReception>();
    public DbSet<HisCatalogItem> HisCatalogItems => Set<HisCatalogItem>();
    public DbSet<HisReceptionResult> HisReceptionResults => Set<HisReceptionResult>();
    public DbSet<PacsStudy> PacsStudies => Set<PacsStudy>();
    public DbSet<CompanionLink> CompanionLinks => Set<CompanionLink>();
    public DbSet<CorporateContract> CorporateContracts => Set<CorporateContract>();
    public DbSet<ContractSupervisor> ContractSupervisors => Set<ContractSupervisor>();
    public DbSet<ContractMember> ContractMembers => Set<ContractMember>();
    public DbSet<ContractDayQuota> ContractDayQuotas => Set<ContractDayQuota>();
    public DbSet<DayVisitStation> DayVisitStations => Set<DayVisitStation>();
    public DbSet<ContractPathwayRule> ContractPathwayRules => Set<ContractPathwayRule>();
    public DbSet<PathwayDefinition> PathwayDefinitions => Set<PathwayDefinition>();
    public DbSet<PathwayStationDef> PathwayStationDefs => Set<PathwayStationDef>();
    public DbSet<PatientPathwayStationProgress> PatientPathwayStationProgresses => Set<PatientPathwayStationProgress>();
    public DbSet<ContractSmsLog> ContractSmsLogs => Set<ContractSmsLog>();
    public DbSet<Patient> Patients => Set<Patient>();
    public DbSet<PatientProfileRevision> PatientProfileRevisions => Set<PatientProfileRevision>();
    public DbSet<FormDefinition> FormDefinitions => Set<FormDefinition>();
    public DbSet<FormChannelPointer> FormChannelPointers => Set<FormChannelPointer>();
    public DbSet<FormSection> FormSections => Set<FormSection>();
    public DbSet<FormItem> FormItems => Set<FormItem>();
    public DbSet<FormResponse> FormResponses => Set<FormResponse>();
    public DbSet<FormAnswer> FormAnswers => Set<FormAnswer>();
    public DbSet<ClinicalVisit> ClinicalVisits => Set<ClinicalVisit>();
    public DbSet<PatientConceptValue> PatientConceptValues => Set<PatientConceptValue>();
    public DbSet<IntakeDocumentGroup> IntakeDocumentGroups => Set<IntakeDocumentGroup>();
    public DbSet<IntakeDocumentFile> IntakeDocumentFiles => Set<IntakeDocumentFile>();
    public DbSet<PatientPhoto> PatientPhotos => Set<PatientPhoto>();
    public DbSet<GpsPoint> GpsPoints => Set<GpsPoint>();
    public DbSet<FraudCaptureSession> FraudCaptureSessions => Set<FraudCaptureSession>();
    public DbSet<EvidencePackage> EvidencePackages => Set<EvidencePackage>();
    public DbSet<PlatformSettings> PlatformSettings => Set<PlatformSettings>();
    public DbSet<PlatformAuditEntry> PlatformAuditEntries => Set<PlatformAuditEntry>();
    public DbSet<SmsCampaignTemplate> SmsCampaignTemplates => Set<SmsCampaignTemplate>();
    public DbSet<ReportTemplate> ReportTemplates => Set<ReportTemplate>();
    public DbSet<ApiAbuseIncident> ApiAbuseIncidents => Set<ApiAbuseIncident>();
    public DbSet<StaffNotice> StaffNotices => Set<StaffNotice>();
    public DbSet<SpecialistChartReadModel> SpecialistChartReadModels => Set<SpecialistChartReadModel>();
    public DbSet<ClinicalChartSummaryReadModel> ClinicalChartSummaryReadModels => Set<ClinicalChartSummaryReadModel>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Id کلاینت‌ساید است؛ ValueGeneratedOnAdd روی Guid باعث DbUpdateConcurrencyException روی SaveChanges می‌شود
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (typeof(EntityBase).IsAssignableFrom(entityType.ClrType))
                modelBuilder.Entity(entityType.ClrType).Property(nameof(EntityBase.Id)).ValueGeneratedNever();
        }

        modelBuilder.Entity<Person>(e =>
        {
            // موبایل تکراری مجاز (چند هویت روی یک شماره)
            e.HasIndex(x => x.Mobile);
            e.Property(x => x.Mobile).HasMaxLength(20).IsRequired();
            e.Property(x => x.NationalId).HasMaxLength(20);
            e.HasIndex(x => x.NationalId)
                .IsUnique()
                .HasFilter("NationalId IS NOT NULL AND NationalId <> ''");
            e.Property(x => x.FirstName).HasMaxLength(100).IsRequired();
            e.Property(x => x.LastName).HasMaxLength(100).IsRequired();
            e.Property(x => x.FatherName).HasMaxLength(100);
        });

        modelBuilder.Entity<User>(e =>
        {
            e.HasOne(x => x.Person).WithMany().HasForeignKey(x => x.PersonId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.PersonId).IsUnique();
            e.Property(x => x.SpecialtyCode).HasMaxLength(64);
            e.Property(x => x.UiPrefsJson).HasMaxLength(2000);
        });

        modelBuilder.Entity<UserRoleAssignment>(e =>
        {
            e.HasOne(x => x.User).WithMany(x => x.Roles).HasForeignKey(x => x.UserId);
            e.HasIndex(x => new { x.UserId, x.Role, x.ContractId });
        });

        modelBuilder.Entity<OtpChallenge>(e =>
        {
            e.HasIndex(x => new { x.Mobile, x.Purpose, x.ExpiresAt });
            e.Property(x => x.Mobile).HasMaxLength(20);
            e.Property(x => x.Purpose).HasMaxLength(32).IsRequired();
        });

        modelBuilder.Entity<AuthSession>(e =>
        {
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).IsRequired(false);
            e.HasIndex(x => new { x.UserId, x.RevokedAt });
            // هر ValidateToken با TokenHash می‌خواند — ایندکس برای جلوگیری از اسکن
            e.HasIndex(x => x.TokenHash);
            e.Property(x => x.TokenHash).HasMaxLength(128);
            e.Property(x => x.PendingMobile).HasMaxLength(20);
            e.Property(x => x.LoginMobile).HasMaxLength(20);
        });

        modelBuilder.Entity<Clinic>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.PreAdmitSupportPhone).HasMaxLength(32);
            e.Property(x => x.SmsSenderNumber).HasMaxLength(64);
            e.Property(x => x.KavenegarApiKey).HasMaxLength(200);
            e.Property(x => x.KavenegarOtpTemplate).HasMaxLength(120);
            e.Property(x => x.ToubaUsername).HasMaxLength(120);
            e.Property(x => x.ToubaPassword).HasMaxLength(200);
            e.Property(x => x.ToubaSendUrl).HasMaxLength(300);
            e.Property(x => x.ToubaOtpMessageTemplate).HasMaxLength(500);
            e.Property(x => x.LogoStorageKey).HasMaxLength(500);
        });

        modelBuilder.Entity<ClinicStation>(e =>
        {
            e.HasOne(x => x.Clinic).WithMany().HasForeignKey(x => x.ClinicId);
            e.HasIndex(x => new { x.ClinicId, x.Code }).IsUnique();
            e.Property(x => x.Code).HasMaxLength(32).IsRequired();
            e.Property(x => x.TitleFa).HasMaxLength(200).IsRequired();
            e.Property(x => x.Category).HasMaxLength(32).IsRequired();
            e.Property(x => x.RoomNumber).HasMaxLength(32);
            e.Property(x => x.PrepInstructions).HasMaxLength(2000);
            e.Property(x => x.WayfindingSteps).HasMaxLength(2000);
        });

        modelBuilder.Entity<HisInsurance>(e =>
        {
            e.HasOne(x => x.Clinic).WithMany().HasForeignKey(x => x.ClinicId);
            e.Property(x => x.ExternalId).HasMaxLength(64).IsRequired();
            e.Property(x => x.Code).HasMaxLength(64);
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.SourceSystem).HasMaxLength(32);
            // ملاک یکتا شناسهٔ دیتابیس HIS است نه Code
            e.HasIndex(x => new { x.ClinicId, x.ExternalId }).IsUnique();
        });

        modelBuilder.Entity<HisExternalValueMap>(e =>
        {
            e.HasOne(x => x.Clinic).WithMany().HasForeignKey(x => x.ClinicId);
            e.Property(x => x.DomainKey).HasMaxLength(64).IsRequired();
            e.Property(x => x.ExternalValue).HasMaxLength(100).IsRequired();
            e.Property(x => x.NabzValue).HasMaxLength(100).IsRequired();
            e.HasIndex(x => new { x.ClinicId, x.DomainKey, x.ExternalValue }).IsUnique();
        });

        modelBuilder.Entity<HisPatientStaging>(e =>
        {
            e.HasOne(x => x.Clinic).WithMany().HasForeignKey(x => x.ClinicId);
            e.HasOne(x => x.MatchedPerson).WithMany().HasForeignKey(x => x.MatchedPersonId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne(x => x.MatchedContractMember).WithMany().HasForeignKey(x => x.MatchedContractMemberId).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.ExternalId).HasMaxLength(64).IsRequired();
            e.Property(x => x.HisInsuranceExternalId).HasMaxLength(64).IsRequired();
            e.Property(x => x.FirstName).HasMaxLength(100).IsRequired();
            e.Property(x => x.LastName).HasMaxLength(100).IsRequired();
            e.Property(x => x.NationalId).HasMaxLength(20);
            e.Property(x => x.PhoneRaw).HasMaxLength(32);
            e.Property(x => x.GenderRaw).HasMaxLength(100);
            e.Property(x => x.GenderNabz).HasMaxLength(20);
            e.Property(x => x.MaritalStatusNabz).HasMaxLength(50);
            e.Property(x => x.JobCategoryNabz).HasMaxLength(200);
            e.Property(x => x.DepartmentNabz).HasMaxLength(200);
            e.Property(x => x.BirthDateJalali).HasMaxLength(32);
            e.Property(x => x.FatherName).HasMaxLength(100);
            e.Property(x => x.MaritalStatus).HasMaxLength(50);
            e.Property(x => x.Department).HasMaxLength(200);
            e.Property(x => x.JobCategory).HasMaxLength(200);
            e.Property(x => x.PersonnelCode).HasMaxLength(64);
            e.HasIndex(x => new { x.ClinicId, x.ExternalId }).IsUnique();
            e.HasIndex(x => new { x.ClinicId, x.HisInsuranceExternalId });
        });

        modelBuilder.Entity<HisReception>(e =>
        {
            e.HasOne(x => x.Clinic).WithMany().HasForeignKey(x => x.ClinicId);
            e.HasOne(x => x.Person).WithMany().HasForeignKey(x => x.PersonId).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.HisInsuranceExternalId).HasMaxLength(64).IsRequired();
            e.Property(x => x.ExternalReceptionId).HasMaxLength(64).IsRequired();
            e.Property(x => x.NationalId).HasMaxLength(20);
            e.Property(x => x.FirstName).HasMaxLength(100).IsRequired();
            e.Property(x => x.LastName).HasMaxLength(100).IsRequired();
            e.Property(x => x.PhoneRaw).HasMaxLength(32);
            e.Property(x => x.GenderRaw).HasMaxLength(100);
            e.HasIndex(x => new { x.ClinicId, x.HisInsuranceExternalId, x.ExternalReceptionId }).IsUnique();
            e.HasIndex(x => new { x.ClinicId, x.HisInsuranceExternalId, x.ReceptionDate });
        });

        modelBuilder.Entity<HisCatalogItem>(e =>
        {
            e.HasOne(x => x.Clinic).WithMany().HasForeignKey(x => x.ClinicId);
            e.Property(x => x.Kind).HasMaxLength(32).IsRequired();
            e.Property(x => x.ExternalId).HasMaxLength(64).IsRequired();
            e.Property(x => x.Code).HasMaxLength(64);
            e.Property(x => x.Title).HasMaxLength(400).IsRequired();
            e.Property(x => x.ParentExternalId).HasMaxLength(64);
            e.Property(x => x.SecondaryExternalId).HasMaxLength(64);
            e.Property(x => x.SourceSystem).HasMaxLength(32);
            e.HasIndex(x => new { x.ClinicId, x.Kind, x.ExternalId }).IsUnique();
            e.HasIndex(x => new { x.ClinicId, x.Kind, x.IsActive });
        });

        modelBuilder.Entity<HisReceptionResult>(e =>
        {
            e.HasOne(x => x.Clinic).WithMany().HasForeignKey(x => x.ClinicId);
            e.Property(x => x.ExternalReceptionId).HasMaxLength(64).IsRequired();
            e.Property(x => x.ExternalLineId).HasMaxLength(64).IsRequired();
            e.Property(x => x.ServiceExternalId).HasMaxLength(64);
            e.Property(x => x.Title).HasMaxLength(400).IsRequired();
            e.Property(x => x.DomainRaw).HasMaxLength(200);
            e.Property(x => x.StatusRaw).HasMaxLength(100);
            e.Property(x => x.ValueRaw).HasMaxLength(1000);
            e.HasIndex(x => new { x.ClinicId, x.ExternalReceptionId, x.ExternalLineId }).IsUnique();
            e.HasIndex(x => new { x.ClinicId, x.ExternalReceptionId });
        });

        // اسکلت PACS — فقط‌خواندنی؛ بدون ادغام صف
        modelBuilder.Entity<PacsStudy>(e =>
        {
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasOne(x => x.Clinic).WithMany().HasForeignKey(x => x.ClinicId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne(x => x.Patient).WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.ExternalStudyId).HasMaxLength(128).IsRequired();
            e.Property(x => x.Modality).HasMaxLength(16).IsRequired();
            e.Property(x => x.TitleFa).HasMaxLength(400).IsRequired();
            e.Property(x => x.Status).HasMaxLength(32).IsRequired();
            e.Property(x => x.SourceSystem).HasMaxLength(32).IsRequired();
            e.HasIndex(x => new { x.ClinicId, x.ExternalStudyId }).IsUnique();
            e.HasIndex(x => x.PatientId);
        });

        // موج ۹ — لینک همراه به پرونده
        modelBuilder.Entity<CompanionLink>(e =>
        {
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasOne(x => x.CompanionUser).WithMany().HasForeignKey(x => x.CompanionUserId)
                .OnDelete(DeleteBehavior.NoAction);
            e.HasOne(x => x.Patient).WithMany().HasForeignKey(x => x.PatientId)
                .OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.Relationship).HasMaxLength(32).IsRequired();
            e.Property(x => x.Permission).HasMaxLength(16).IsRequired();
            e.HasIndex(x => new { x.CompanionUserId, x.PatientId }).IsUnique();
            e.HasIndex(x => x.PatientId);
        });

        modelBuilder.Entity<CorporateContract>(e =>
        {
            e.Property(x => x.PartnerLogoStorageKey).HasMaxLength(500);
            e.Property(x => x.HisInsuranceExternalId).HasMaxLength(64);
            e.Property(x => x.HisInsuranceCode).HasMaxLength(64);
            e.Property(x => x.HisInsuranceTitle).HasMaxLength(200);
            e.HasOne(x => x.Clinic).WithMany().HasForeignKey(x => x.ClinicId);
            e.HasIndex(x => x.Code);
            e.HasIndex(x => new { x.ClinicId, x.HisInsuranceExternalId });
            e.HasOne(x => x.Supervisor).WithOne(x => x.Contract).HasForeignKey<ContractSupervisor>(x => x.ContractId);
        });

        modelBuilder.Entity<ContractSupervisor>(e =>
        {
            e.HasOne(x => x.Person).WithMany().HasForeignKey(x => x.PersonId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ContractDayQuota>(e =>
        {
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.GenderFilter).HasMaxLength(16).IsRequired();
            e.Property(x => x.FillFormula).HasMaxLength(32).IsRequired();
            e.Property(x => x.Notes).HasMaxLength(512);
            e.HasOne(x => x.Contract).WithMany().HasForeignKey(x => x.ContractId);
            e.HasIndex(x => new { x.ContractId, x.Date }).IsUnique();
        });

        modelBuilder.Entity<DayVisitStation>(e =>
        {
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.RoomCode).HasMaxLength(64).IsRequired();
            e.Property(x => x.TitleFa).HasMaxLength(256).IsRequired();
            e.Property(x => x.Status).HasMaxLength(32).IsRequired();
            // NoAction — جلوگیری از multiple cascade paths روی SQL Server
            e.HasOne(x => x.Clinic).WithMany().HasForeignKey(x => x.ClinicId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne(x => x.Patient).WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(x => new { x.PatientId, x.VisitDate, x.StepOrder }).IsUnique();
            e.HasIndex(x => new { x.ClinicId, x.RoomCode, x.VisitDate, x.Status });
        });

        modelBuilder.Entity<ContractMember>(e =>
        {
            e.HasOne(x => x.Contract).WithMany(x => x.Members).HasForeignKey(x => x.ContractId);
            e.HasOne(x => x.Person).WithMany().HasForeignKey(x => x.PersonId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.InviteToken).IsUnique();
            // در یک قرارداد یک Person تکراری مجاز نیست
            e.HasIndex(x => new { x.ContractId, x.PersonId }).IsUnique();
            e.Property(x => x.IntroducedMobile).HasMaxLength(20);
            e.Property(x => x.AppointmentStatus).HasMaxLength(32).IsRequired();
        });

        modelBuilder.Entity<Patient>(e =>
        {
            e.HasOne(x => x.Clinic).WithMany().HasForeignKey(x => x.ClinicId);
            e.HasOne(x => x.Person).WithMany().HasForeignKey(x => x.PersonId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.OwnerUser).WithMany().HasForeignKey(x => x.OwnerUserId);
            e.HasIndex(x => new { x.ClinicId, x.PersonId }).IsUnique();
            e.HasIndex(x => x.OwnerUserId)
                .IsUnique()
                .HasFilter("OwnerUserId IS NOT NULL");
            e.Property(x => x.Description).HasMaxLength(2000);
            e.Property(x => x.HomePostalCode).HasMaxLength(10);
        });

        modelBuilder.Entity<PatientProfileRevision>(e =>
        {
            e.HasOne(x => x.Patient).WithMany().HasForeignKey(x => x.PatientId);
            e.HasOne(x => x.ChangedByUser).WithMany().HasForeignKey(x => x.ChangedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.PatientId, x.At });
            e.Property(x => x.Field).HasMaxLength(64).IsRequired();
            e.Property(x => x.Source).HasMaxLength(32).IsRequired();
            e.Property(x => x.OldValue).HasMaxLength(2000);
            e.Property(x => x.NewValue).HasMaxLength(2000);
        });

        modelBuilder.Entity<FormDefinition>(e =>
        {
            e.Property(x => x.Id).ValueGeneratedNever();
            // Kind داخل یکتایی است تا PreAdmit و Clinical کلینیک هم‌کد نشوند
            e.HasIndex(x => new { x.ClinicId, x.Kind, x.Code, x.Version })
                .IsUnique()
                .HasFilter("[OwnerUserId] IS NULL");
            // فرم اختصاصی پزشک (legacy)
            e.HasIndex(x => new { x.ClinicId, x.Kind, x.Code, x.Version, x.OwnerUserId })
                .IsUnique()
                .HasFilter("[OwnerUserId] IS NOT NULL");
            e.HasIndex(x => new { x.ClinicId, x.Kind, x.SortOrder });
        });

        modelBuilder.Entity<FormChannelPointer>(e =>
        {
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Code).HasMaxLength(128).IsRequired();
            e.HasIndex(x => new { x.ClinicId, x.Kind, x.Code }).IsUnique();
            e.HasOne(x => x.ActiveFormDefinition).WithMany()
                .HasForeignKey(x => x.ActiveFormDefinitionId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.PreviewFormDefinition).WithMany()
                .HasForeignKey(x => x.PreviewFormDefinitionId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<FormSection>(e =>
        {
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasOne(x => x.Form).WithMany(x => x.Sections).HasForeignKey(x => x.FormId);
        });

        modelBuilder.Entity<FormItem>(e =>
        {
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasOne(x => x.Form).WithMany(x => x.Items).HasForeignKey(x => x.FormId);
            e.HasOne(x => x.Section).WithMany().HasForeignKey(x => x.SectionId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<FormResponse>(e =>
        {
            // Id از EntityBase کلاینت‌ساید است؛ ValueGeneratedOnAdd باعث state غلط و 409 روی insert می‌شد
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.FormCode).HasMaxLength(128).IsRequired();
            e.HasOne(x => x.Patient).WithMany().HasForeignKey(x => x.PatientId);
            e.HasOne(x => x.Form).WithMany().HasForeignKey(x => x.FormId);
            e.HasOne(x => x.Visit).WithMany(x => x.Responses).HasForeignKey(x => x.VisitId)
                .OnDelete(DeleteBehavior.Restrict);
            // پیش‌پذیرش: یک پاسخ per بیمار/فرم
            e.HasIndex(x => new { x.PatientId, x.FormId })
                .IsUnique()
                .HasFilter("[AuthorUserId] IS NULL AND [VisitId] IS NULL");
            // بالینی: یک پاسخ per نویسنده و جلسه
            e.HasIndex(x => new { x.PatientId, x.FormId, x.AuthorUserId, x.VisitId })
                .IsUnique()
                .HasFilter("[AuthorUserId] IS NOT NULL AND [VisitId] IS NOT NULL");
            // LatestSubmitted پیش‌پذیرش
            e.HasIndex(x => new { x.PatientId, x.Status })
                .HasDatabaseName("IX_FormResponses_Preadmit_Patient_Status")
                .HasFilter("[AuthorUserId] IS NULL AND [VisitId] IS NULL");
            e.HasIndex(x => new { x.PatientId, x.FormCode, x.Status })
                .HasDatabaseName("IX_FormResponses_Preadmit_Patient_Code_Status")
                .HasFilter("[AuthorUserId] IS NULL AND [VisitId] IS NULL");
        });

        modelBuilder.Entity<FormAnswer>(e =>
        {
            e.Property(x => x.Id).ValueGeneratedNever();
            // طول محدود برای ایندکس یکتا (upsert بر اساس ItemCode)
            e.Property(x => x.ItemCode).HasMaxLength(128).IsRequired();
            e.HasOne(x => x.Response).WithMany(x => x.Answers).HasForeignKey(x => x.ResponseId);
            e.HasIndex(x => new { x.ResponseId, x.ItemCode }).IsUnique();
        });

        modelBuilder.Entity<ClinicalVisit>(e =>
        {
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasOne(x => x.Patient).WithMany().HasForeignKey(x => x.PatientId);
            e.Property(x => x.ExternalHisReceptionId).HasMaxLength(64);
            e.Property(x => x.HisInsuranceExternalId).HasMaxLength(64);
            // حداکثر یک visit باز per بیمار در کلینیک
            e.HasIndex(x => new { x.ClinicId, x.PatientId })
                .IsUnique()
                .HasFilter("[ClosedAt] IS NULL");
        });

        modelBuilder.Entity<PatientConceptValue>(e =>
        {
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.ConceptKey).HasMaxLength(128).IsRequired();
            e.Property(x => x.System).HasMaxLength(32).IsRequired();
            e.HasOne(x => x.Patient).WithMany().HasForeignKey(x => x.PatientId);
            e.HasIndex(x => new { x.PatientId, x.System, x.ConceptKey }).IsUnique();
        });

        modelBuilder.Entity<IntakeDocumentGroup>(e =>
        {
            e.HasOne(x => x.Patient).WithMany().HasForeignKey(x => x.PatientId);
            e.HasIndex(x => new { x.PatientId, x.UploadedAt })
                .HasDatabaseName("IX_IntakeDocumentGroups_Patient_UploadedAt");
        });

        modelBuilder.Entity<IntakeDocumentFile>(e =>
        {
            e.HasOne(x => x.Group).WithMany(x => x.Files).HasForeignKey(x => x.GroupId);
            e.HasIndex(x => x.GroupId)
                .HasDatabaseName("IX_IntakeDocumentFiles_Group_Active")
                .HasFilter("[DeletedAt] IS NULL");
        });

        modelBuilder.Entity<PatientPhoto>(e =>
        {
            e.HasOne(x => x.Patient).WithMany().HasForeignKey(x => x.PatientId);
            e.Property(x => x.MimeType).HasMaxLength(100);
            e.HasIndex(x => new { x.PatientId, x.Kind, x.DeletedAt })
                .HasDatabaseName("IX_PatientPhotos_Patient_Kind_Deleted");
        });

        modelBuilder.Entity<GpsPoint>(e =>
        {
            e.HasOne(x => x.Patient).WithMany().HasForeignKey(x => x.PatientId);
            e.HasIndex(x => new { x.PatientId, x.CapturedAt })
                .HasDatabaseName("IX_GpsPoints_Patient_CapturedAt");
        });

        modelBuilder.Entity<FraudCaptureSession>(e =>
        {
            e.HasOne(x => x.Patient).WithMany().HasForeignKey(x => x.PatientId);
            e.Property(x => x.WireWrapKey).HasMaxLength(128);
        });

        modelBuilder.Entity<EvidencePackage>(e =>
        {
            e.HasOne(x => x.Patient).WithMany().HasForeignKey(x => x.PatientId);
        });

        modelBuilder.Entity<ContractPathwayRule>(e =>
        {
            e.HasOne(x => x.Contract).WithMany(x => x.PathwayRules).HasForeignKey(x => x.ContractId);
        });

        modelBuilder.Entity<PathwayDefinition>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Code).HasMaxLength(64).IsRequired();
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.Description).HasMaxLength(1000);
            e.Property(x => x.Gender).HasMaxLength(16).IsRequired();
            e.Property(x => x.JobCategory).HasMaxLength(64).IsRequired();
        });

        modelBuilder.Entity<PathwayStationDef>(e =>
        {
            e.HasOne(x => x.PathwayDefinition).WithMany(x => x.Stations).HasForeignKey(x => x.PathwayDefinitionId);
            e.HasIndex(x => new { x.PathwayDefinitionId, x.StepOrder });
            e.Property(x => x.RoomCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.TitleFa).HasMaxLength(200).IsRequired();
        });

        modelBuilder.Entity<PatientPathwayStationProgress>(e =>
        {
            e.HasOne(x => x.Patient).WithMany().HasForeignKey(x => x.PatientId);
            e.HasOne(x => x.PathwayStationDef).WithMany().HasForeignKey(x => x.PathwayStationDefId)
                .OnDelete(DeleteBehavior.Restrict);
            // یک تأیید به‌ازای هر ایستگاه قالب برای هر بیمار
            e.HasIndex(x => new { x.PatientId, x.PathwayStationDefId }).IsUnique();
        });

        modelBuilder.Entity<ContractSmsLog>(e =>
        {
            e.HasOne(x => x.Contract).WithMany(x => x.SmsLogs).HasForeignKey(x => x.ContractId);
        });

        modelBuilder.Entity<MultiSessionAlert>(e =>
        {
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId);
        });

        modelBuilder.Entity<SmsCampaignTemplate>(e =>
        {
            e.Property(x => x.Code).HasMaxLength(64).IsRequired();
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.ProviderTemplateName).HasMaxLength(120);
            e.Property(x => x.TokenKeysJson).HasMaxLength(500).IsRequired();
            e.HasIndex(x => x.SortOrder);
        });

        modelBuilder.Entity<ReportTemplate>(e =>
        {
            e.Property(x => x.Code).HasMaxLength(64).IsRequired();
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.CreatedByActor).HasMaxLength(120).IsRequired();
            e.Property(x => x.DefinitionJson).IsRequired();
            e.HasIndex(x => new { x.ClinicId, x.Code, x.Version }).IsUnique();
            e.HasIndex(x => new { x.ClinicId, x.Status });
        });

        modelBuilder.Entity<ApiAbuseIncident>(e =>
        {
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).IsRequired(false);
            e.HasIndex(x => x.CreatedAt);
            e.HasIndex(x => new { x.Acknowledged, x.CreatedAt });
            e.Property(x => x.ClientIp).HasMaxLength(64);
            e.Property(x => x.DominantFingerprint).HasMaxLength(240).IsRequired();
            e.Property(x => x.Severity).HasMaxLength(32).IsRequired();
            e.Property(x => x.Detail).HasMaxLength(500);
            e.Property(x => x.AcknowledgedBy).HasMaxLength(120);
        });

        modelBuilder.Entity<StaffNotice>(e =>
        {
            e.HasOne(x => x.Clinic).WithMany().HasForeignKey(x => x.ClinicId).IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);
            e.HasOne(x => x.Patient).WithMany().HasForeignKey(x => x.PatientId).IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.Kind).HasMaxLength(64).IsRequired();
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.Body).HasMaxLength(1000).IsRequired();
            e.Property(x => x.AudienceRoles).HasMaxLength(64).IsRequired();
            e.HasIndex(x => new { x.Acknowledged, x.CreatedAt });
            e.HasIndex(x => new { x.Kind, x.PatientId, x.Acknowledged });
        });

        modelBuilder.Entity<SpecialistChartReadModel>(e =>
        {
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasOne(x => x.Patient).WithMany().HasForeignKey(x => x.PatientId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.PatientId).IsUnique();
            e.Property(x => x.ChartJson).IsRequired();
        });

        modelBuilder.Entity<ClinicalChartSummaryReadModel>(e =>
        {
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasOne(x => x.Patient).WithMany().HasForeignKey(x => x.PatientId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.ResponseId).IsUnique();
            e.HasIndex(x => x.VisitId);
            e.HasIndex(x => new { x.PatientId, x.VisitId });
            e.HasIndex(x => x.FormId);
            e.Property(x => x.FormCode).HasMaxLength(128).IsRequired();
            e.Property(x => x.FormTitle).HasMaxLength(256).IsRequired();
            e.Property(x => x.Status).HasMaxLength(32).IsRequired();
            e.Property(x => x.SummaryJson).IsRequired();
        });
    }
}
