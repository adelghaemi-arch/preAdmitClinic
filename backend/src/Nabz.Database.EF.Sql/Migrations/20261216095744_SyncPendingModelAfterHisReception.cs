/*
 File: backend/src/Nabz.Database.EF.Sql/Migrations/20261216095744_SyncPendingModelAfterHisReception.cs
 Description: جدول HisReceptions + هم‌ترازی snapshot پس از مایگریشن‌های دستی
 Parent Dependencies: NabzDbContextModelSnapshot
 */
using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nabz.Database.EF.Sql.Migrations
{
    /// <inheritdoc />
    public partial class SyncPendingModelAfterHisReception : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "HisReceptions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClinicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    HisInsuranceExternalId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ExternalReceptionId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    NationalId = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    ReceptionDate = table.Column<DateOnly>(type: "date", nullable: true),
                    IsCancelled = table.Column<bool>(type: "bit", nullable: false),
                    FirstName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    LastName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    PhoneRaw = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    GenderRaw = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    PersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastSyncedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HisReceptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_HisReceptions_Clinics_ClinicId",
                        column: x => x.ClinicId,
                        principalTable: "Clinics",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_HisReceptions_Persons_PersonId",
                        column: x => x.PersonId,
                        principalTable: "Persons",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_HisReceptions_ClinicId_HisInsuranceExternalId_ExternalReceptionId",
                table: "HisReceptions",
                columns: new[] { "ClinicId", "HisInsuranceExternalId", "ExternalReceptionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HisReceptions_ClinicId_HisInsuranceExternalId_ReceptionDate",
                table: "HisReceptions",
                columns: new[] { "ClinicId", "HisInsuranceExternalId", "ReceptionDate" });

            migrationBuilder.CreateIndex(
                name: "IX_HisReceptions_PersonId",
                table: "HisReceptions",
                column: "PersonId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "HisReceptions");
        }
    }
}
