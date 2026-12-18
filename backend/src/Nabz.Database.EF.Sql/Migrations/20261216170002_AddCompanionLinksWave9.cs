/*
 File: backend/src/Nabz.Database.EF.Sql/Migrations/20261216170002_AddCompanionLinksWave9.cs
 Description: موج ۹ — جدول CompanionLinks
 Parent Dependencies: NabzDbContext
 */

using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nabz.Database.EF.Sql.Migrations
{
    /// <inheritdoc />
    public partial class AddCompanionLinksWave9 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CompanionLinks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompanionUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PatientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Relationship = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Permission = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    VisJourney = table.Column<bool>(type: "bit", nullable: false),
                    VisResults = table.Column<bool>(type: "bit", nullable: false),
                    VisDiagnoses = table.Column<bool>(type: "bit", nullable: false),
                    VisMedications = table.Column<bool>(type: "bit", nullable: false),
                    VisAllergies = table.Column<bool>(type: "bit", nullable: false),
                    VisFamilyHistory = table.Column<bool>(type: "bit", nullable: false),
                    VisReports = table.Column<bool>(type: "bit", nullable: false),
                    VisClinicalIntake = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanionLinks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CompanionLinks_Patients_PatientId",
                        column: x => x.PatientId,
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CompanionLinks_Users_CompanionUserId",
                        column: x => x.CompanionUserId,
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_CompanionLinks_CompanionUserId_PatientId",
                table: "CompanionLinks",
                columns: new[] { "CompanionUserId", "PatientId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CompanionLinks_PatientId",
                table: "CompanionLinks",
                column: "PatientId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CompanionLinks");
        }
    }
}
