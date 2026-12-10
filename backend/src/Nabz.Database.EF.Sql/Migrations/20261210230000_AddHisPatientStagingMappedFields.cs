/*
 File: backend/src/Nabz.Database.EF.Sql/Migrations/20261210230000_AddHisPatientStagingMappedFields.cs
 Description: ستون‌های Nabz مپ‌شده برای تاهل/رده/واحد روی staging
 Parent Dependencies: HisPatientStaging
 */

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Nabz.Database.EF.Sql;

#nullable disable

namespace Nabz.Database.EF.Sql.Migrations;

[DbContext(typeof(NabzDbContext))]
[Migration("20261210230000_AddHisPatientStagingMappedFields")]
public partial class AddHisPatientStagingMappedFields : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "MaritalStatusNabz",
            table: "HisPatientStagings",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "JobCategoryNabz",
            table: "HisPatientStagings",
            type: "nvarchar(200)",
            maxLength: 200,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "DepartmentNabz",
            table: "HisPatientStagings",
            type: "nvarchar(200)",
            maxLength: 200,
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "MaritalStatusNabz", table: "HisPatientStagings");
        migrationBuilder.DropColumn(name: "JobCategoryNabz", table: "HisPatientStagings");
        migrationBuilder.DropColumn(name: "DepartmentNabz", table: "HisPatientStagings");
    }
}
