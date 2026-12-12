/*
 File: backend/src/Nabz.Database.EF.Sql/Migrations/20261212103049_SyncPendingModel.cs
 Description: هم‌تراز کردن snapshot با مدل؛ اسکیمای HIS/قرارداد قبلاً در مایگریشن‌های دستی اعمال شده
 Parent Dependencies: NabzDbContextModelSnapshot
 */

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nabz.Database.EF.Sql.Migrations
{
    /// <inheritdoc />
    public partial class SyncPendingModel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // اسکیما در مایگریشن‌های 20261210* ساخته شده؛ این فقط snapshot را قفل می‌کند
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
