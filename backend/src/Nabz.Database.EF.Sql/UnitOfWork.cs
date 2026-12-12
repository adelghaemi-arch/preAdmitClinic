/*
 File: backend/src/Nabz.Database.EF.Sql/UnitOfWork.cs
 Description: SaveChanges پشت IUnitOfWork؛ نقض یکتای کدملی / visit باز → پیام دامنه
 Parent Dependencies: NabzDbContext, IUnitOfWork
 */

using Microsoft.EntityFrameworkCore;
using Nabz.Application.Abstractions;
using Nabz.Domain.Entities;

namespace Nabz.Database.EF.Sql;

public sealed class UnitOfWork(NabzDbContext db) : IUnitOfWork
{
    /// <summary>کد داخلی برای بازیابی Ensure ویزیت پس از مسابقهٔ هم‌زمان</summary>
    public const string ClinicalVisitOpenConflictCode = "CLINICAL_VISIT_OPEN_CONFLICT";

    public async Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        try
        {
            return await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (LooksLikeNationalIdUnique(ex))
        {
            // Service لایهٔ EF ندارد؛ پیام فارسی برای Conflict کنترلر
            throw new InvalidOperationException("این کد ملی قبلاً ثبت شده است.", ex);
        }
        catch (DbUpdateException ex) when (LooksLikeOpenClinicalVisitUnique(ex))
        {
            // موجودیت Added ناموفق را جدا کن تا GetOpen بعدی از DB بخواند
            foreach (var entry in db.ChangeTracker.Entries<ClinicalVisit>())
            {
                if (entry.State == EntityState.Added)
                    entry.State = EntityState.Detached;
            }
            throw new InvalidOperationException(ClinicalVisitOpenConflictCode, ex);
        }
    }

    private static bool LooksLikeNationalIdUnique(DbUpdateException ex)
    {
        var msg = ex.InnerException?.Message ?? ex.Message;
        if (string.IsNullOrEmpty(msg)) return false;
        // ایندکس فیلترشدهٔ Persons.NationalId (+ تطبیق عمومی unique)
        return msg.Contains("IX_Persons_NationalId", StringComparison.OrdinalIgnoreCase)
               || (msg.Contains("NationalId", StringComparison.OrdinalIgnoreCase)
                   && (msg.Contains("unique", StringComparison.OrdinalIgnoreCase)
                       || msg.Contains("UNIQUE", StringComparison.Ordinal)
                       || msg.Contains("duplicate", StringComparison.OrdinalIgnoreCase)));
    }

    private static bool LooksLikeOpenClinicalVisitUnique(DbUpdateException ex)
    {
        var msg = ex.InnerException?.Message ?? ex.Message;
        if (string.IsNullOrEmpty(msg)) return false;
        return msg.Contains("IX_ClinicalVisits_ClinicId_PatientId", StringComparison.OrdinalIgnoreCase)
               || (msg.Contains("ClinicalVisits", StringComparison.OrdinalIgnoreCase)
                   && (msg.Contains("duplicate", StringComparison.OrdinalIgnoreCase)
                       || msg.Contains("unique", StringComparison.OrdinalIgnoreCase)));
    }
}
