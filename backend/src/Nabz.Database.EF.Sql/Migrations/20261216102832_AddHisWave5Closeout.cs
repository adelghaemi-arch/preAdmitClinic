/*
 File: backend/src/Nabz.Database.EF.Sql/Migrations/20261216102832_AddHisWave5Closeout.cs
 Description: موج ۵ — HisCatalogItems، HisReceptionResults، لینک HisReception روی ClinicalVisit
 Parent Dependencies: NabzDbContext
 */

using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nabz.Database.EF.Sql.Migrations
{
    /// <inheritdoc />
    public partial class AddHisWave5Closeout : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ExternalHisReceptionId",
                table: "ClinicalVisits",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HisInsuranceExternalId",
                table: "ClinicalVisits",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "HisCatalogItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClinicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ExternalId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    Title = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    ParentExternalId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    SecondaryExternalId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    LastSyncedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SourceSystem = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HisCatalogItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_HisCatalogItems_Clinics_ClinicId",
                        column: x => x.ClinicId,
                        principalTable: "Clinics",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "HisReceptionResults",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClinicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExternalReceptionId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ExternalLineId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ServiceExternalId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    Title = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                    DomainRaw = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    StatusRaw = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ValueRaw = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    LastSyncedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HisReceptionResults", x => x.Id);
                    table.ForeignKey(
                        name: "FK_HisReceptionResults_Clinics_ClinicId",
                        column: x => x.ClinicId,
                        principalTable: "Clinics",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_HisCatalogItems_ClinicId_Kind_ExternalId",
                table: "HisCatalogItems",
                columns: new[] { "ClinicId", "Kind", "ExternalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HisCatalogItems_ClinicId_Kind_IsActive",
                table: "HisCatalogItems",
                columns: new[] { "ClinicId", "Kind", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_HisReceptionResults_ClinicId_ExternalReceptionId",
                table: "HisReceptionResults",
                columns: new[] { "ClinicId", "ExternalReceptionId" });

            migrationBuilder.CreateIndex(
                name: "IX_HisReceptionResults_ClinicId_ExternalReceptionId_ExternalLineId",
                table: "HisReceptionResults",
                columns: new[] { "ClinicId", "ExternalReceptionId", "ExternalLineId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "HisCatalogItems");

            migrationBuilder.DropTable(
                name: "HisReceptionResults");

            migrationBuilder.DropColumn(
                name: "ExternalHisReceptionId",
                table: "ClinicalVisits");

            migrationBuilder.DropColumn(
                name: "HisInsuranceExternalId",
                table: "ClinicalVisits");
        }
    }
}
