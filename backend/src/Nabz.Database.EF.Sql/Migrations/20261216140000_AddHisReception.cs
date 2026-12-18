/*
 File: backend/src/Nabz.Database.EF.Sql/Migrations/20261216140000_AddHisReception.cs
 Description: no-op — جدول HisReceptions در SyncPendingModelAfterHisReception ساخته می‌شود
 Parent Dependencies: 20261216095744_SyncPendingModelAfterHisReception
 */

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Nabz.Database.EF.Sql;

#nullable disable

namespace Nabz.Database.EF.Sql.Migrations;

[DbContext(typeof(NabzDbContext))]
[Migration("20261216140000_AddHisReception")]
public partial class AddHisReception : Migration
{
    // اسکیما در مایگریشن سینک قبلی با snapshot اعمال می‌شود؛ این فقط تاریخچهٔ نام‌گذاری را نگه می‌دارد
    protected override void Up(MigrationBuilder migrationBuilder)
    {
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
    }
}
