/*
 File: backend/src/Nabz.Database.EF.Sql/Migrations/20261210190000_AddHisInsuranceCatalog.cs
 Description: جدول HisInsurances (ExternalId + وضعیت) + پیوند بیمه روی قرارداد
 Parent Dependencies: HisInsurance, CorporateContract
 */

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Nabz.Database.EF.Sql;

#nullable disable

namespace Nabz.Database.EF.Sql.Migrations;

[DbContext(typeof(NabzDbContext))]
[Migration("20261210190000_AddHisInsuranceCatalog")]
public partial class AddHisInsuranceCatalog : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "HisInsurances",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ClinicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ExternalId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                LastSyncedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                SourceSystem = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_HisInsurances", x => x.Id);
                table.ForeignKey(
                    name: "FK_HisInsurances_Clinics_ClinicId",
                    column: x => x.ClinicId,
                    principalTable: "Clinics",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_HisInsurances_ClinicId_ExternalId",
            table: "HisInsurances",
            columns: new[] { "ClinicId", "ExternalId" },
            unique: true);

        migrationBuilder.AddColumn<string>(
            name: "HisInsuranceExternalId",
            table: "CorporateContracts",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "HisInsuranceCode",
            table: "CorporateContracts",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "HisInsuranceTitle",
            table: "CorporateContracts",
            type: "nvarchar(200)",
            maxLength: 200,
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_CorporateContracts_ClinicId_HisInsuranceExternalId",
            table: "CorporateContracts",
            columns: new[] { "ClinicId", "HisInsuranceExternalId" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_CorporateContracts_ClinicId_HisInsuranceExternalId",
            table: "CorporateContracts");
        migrationBuilder.DropColumn(name: "HisInsuranceExternalId", table: "CorporateContracts");
        migrationBuilder.DropColumn(name: "HisInsuranceCode", table: "CorporateContracts");
        migrationBuilder.DropColumn(name: "HisInsuranceTitle", table: "CorporateContracts");
        migrationBuilder.DropTable(name: "HisInsurances");
    }
}
