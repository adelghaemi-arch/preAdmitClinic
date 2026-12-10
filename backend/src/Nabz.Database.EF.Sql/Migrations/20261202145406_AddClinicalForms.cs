/*
 File: backend/src/Nabz.Database.EF.Sql/Migrations/20261202145406_AddClinicalForms.cs
 Description: Kind/Owner فرم، ClinicalVisit، PatientConceptValue، ایندکس فیلترشده پاسخ
 Parent Dependencies: FormEntities, NabzDbContext
 */

using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nabz.Database.EF.Sql.Migrations
{
    /// <inheritdoc />
    public partial class AddClinicalForms : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_FormResponses_PatientId_FormId",
                table: "FormResponses");

            migrationBuilder.DropIndex(
                name: "IX_FormDefinitions_ClinicId_Code_Version",
                table: "FormDefinitions");

            migrationBuilder.AddColumn<Guid>(
                name: "AuthorUserId",
                table: "FormResponses",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "VisitId",
                table: "FormResponses",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Kind",
                table: "FormDefinitions",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "OwnerScope",
                table: "FormDefinitions",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                table: "FormDefinitions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ClinicalVisits",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClinicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PatientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OpenedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OpenedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ClosedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClinicalVisits", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ClinicalVisits_Patients_PatientId",
                        column: x => x.PatientId,
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PatientConceptValues",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PatientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConceptKey = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    System = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ValueCode = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ValueRaw = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SourceResponseId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PatientConceptValues", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PatientConceptValues_Patients_PatientId",
                        column: x => x.PatientId,
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FormResponses_PatientId_FormId",
                table: "FormResponses",
                columns: new[] { "PatientId", "FormId" },
                unique: true,
                filter: "[AuthorUserId] IS NULL AND [VisitId] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_FormResponses_PatientId_FormId_AuthorUserId_VisitId",
                table: "FormResponses",
                columns: new[] { "PatientId", "FormId", "AuthorUserId", "VisitId" },
                unique: true,
                filter: "[AuthorUserId] IS NOT NULL AND [VisitId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_FormResponses_VisitId",
                table: "FormResponses",
                column: "VisitId");

            migrationBuilder.CreateIndex(
                name: "IX_FormDefinitions_ClinicId_Kind_Code_Version",
                table: "FormDefinitions",
                columns: new[] { "ClinicId", "Kind", "Code", "Version" },
                unique: true,
                filter: "[OwnerUserId] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_FormDefinitions_ClinicId_Kind_Code_Version_OwnerUserId",
                table: "FormDefinitions",
                columns: new[] { "ClinicId", "Kind", "Code", "Version", "OwnerUserId" },
                unique: true,
                filter: "[OwnerUserId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_FormDefinitions_ClinicId_Kind_SortOrder",
                table: "FormDefinitions",
                columns: new[] { "ClinicId", "Kind", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalVisits_ClinicId_PatientId",
                table: "ClinicalVisits",
                columns: new[] { "ClinicId", "PatientId" },
                unique: true,
                filter: "[ClosedAt] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalVisits_PatientId",
                table: "ClinicalVisits",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_PatientConceptValues_PatientId_System_ConceptKey",
                table: "PatientConceptValues",
                columns: new[] { "PatientId", "System", "ConceptKey" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_FormResponses_ClinicalVisits_VisitId",
                table: "FormResponses",
                column: "VisitId",
                principalTable: "ClinicalVisits",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FormResponses_ClinicalVisits_VisitId",
                table: "FormResponses");

            migrationBuilder.DropTable(
                name: "ClinicalVisits");

            migrationBuilder.DropTable(
                name: "PatientConceptValues");

            migrationBuilder.DropIndex(
                name: "IX_FormResponses_PatientId_FormId",
                table: "FormResponses");

            migrationBuilder.DropIndex(
                name: "IX_FormResponses_PatientId_FormId_AuthorUserId_VisitId",
                table: "FormResponses");

            migrationBuilder.DropIndex(
                name: "IX_FormResponses_VisitId",
                table: "FormResponses");

            migrationBuilder.DropIndex(
                name: "IX_FormDefinitions_ClinicId_Kind_Code_Version",
                table: "FormDefinitions");

            migrationBuilder.DropIndex(
                name: "IX_FormDefinitions_ClinicId_Kind_Code_Version_OwnerUserId",
                table: "FormDefinitions");

            migrationBuilder.DropIndex(
                name: "IX_FormDefinitions_ClinicId_Kind_SortOrder",
                table: "FormDefinitions");

            migrationBuilder.DropColumn(
                name: "AuthorUserId",
                table: "FormResponses");

            migrationBuilder.DropColumn(
                name: "VisitId",
                table: "FormResponses");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "FormDefinitions");

            migrationBuilder.DropColumn(
                name: "OwnerScope",
                table: "FormDefinitions");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "FormDefinitions");

            migrationBuilder.CreateIndex(
                name: "IX_FormResponses_PatientId_FormId",
                table: "FormResponses",
                columns: new[] { "PatientId", "FormId" });

            migrationBuilder.CreateIndex(
                name: "IX_FormDefinitions_ClinicId_Code_Version",
                table: "FormDefinitions",
                columns: new[] { "ClinicId", "Code", "Version" });
        }
    }
}
