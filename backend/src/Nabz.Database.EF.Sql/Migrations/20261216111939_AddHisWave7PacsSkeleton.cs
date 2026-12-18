/*
 File: backend/src/Nabz.Database.EF.Sql/Migrations/20261216111939_AddHisWave7PacsSkeleton.cs
 Description: موج ۷ — جدول PacsStudies اسکلت فقط‌خواندنی
 Parent Dependencies: NabzDbContext
 */

using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nabz.Database.EF.Sql.Migrations
{
    /// <inheritdoc />
    public partial class AddHisWave7PacsSkeleton : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PacsStudies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClinicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PatientId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ExternalStudyId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Modality = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    TitleFa = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                    StudyDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    SourceSystem = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    LastSyncedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PacsStudies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PacsStudies_Clinics_ClinicId",
                        column: x => x.ClinicId,
                        principalTable: "Clinics",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PacsStudies_Patients_PatientId",
                        column: x => x.PatientId,
                        principalTable: "Patients",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_PacsStudies_ClinicId_ExternalStudyId",
                table: "PacsStudies",
                columns: new[] { "ClinicId", "ExternalStudyId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PacsStudies_PatientId",
                table: "PacsStudies",
                column: "PatientId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PacsStudies");
        }
    }
}
