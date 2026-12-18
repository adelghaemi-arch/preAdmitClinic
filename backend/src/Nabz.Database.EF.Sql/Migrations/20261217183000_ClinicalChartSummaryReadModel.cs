/*
 File: backend/src/Nabz.Database.EF.Sql/Migrations/20261217183000_ClinicalChartSummaryReadModel.cs
 Description: جدول فلت ClinicalChartSummaryReadModels
 Parent Dependencies: ClinicalChartSummaryReadModel
 */
using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Nabz.Database.EF.Sql;

#nullable disable

namespace Nabz.Database.EF.Sql.Migrations;

[DbContext(typeof(NabzDbContext))]
[Migration("20261217183000_ClinicalChartSummaryReadModel")]
public partial class ClinicalChartSummaryReadModel : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ClinicalChartSummaryReadModels",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                PatientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ClinicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                VisitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ResponseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                FormId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                FormCode = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                FormTitle = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                AuthorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                SubmittedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                FilledCount = table.Column<int>(type: "int", nullable: false),
                ItemCount = table.Column<int>(type: "int", nullable: false),
                SpecialCount = table.Column<int>(type: "int", nullable: false),
                RedFlagCount = table.Column<int>(type: "int", nullable: false),
                SummaryJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                SchemaVersion = table.Column<int>(type: "int", nullable: false),
                BuiltAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                SourceUpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ClinicalChartSummaryReadModels", x => x.Id);
                table.ForeignKey(
                    name: "FK_ClinicalChartSummaryReadModels_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ClinicalChartSummaryReadModels_ResponseId",
            table: "ClinicalChartSummaryReadModels",
            column: "ResponseId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ClinicalChartSummaryReadModels_VisitId",
            table: "ClinicalChartSummaryReadModels",
            column: "VisitId");

        migrationBuilder.CreateIndex(
            name: "IX_ClinicalChartSummaryReadModels_PatientId_VisitId",
            table: "ClinicalChartSummaryReadModels",
            columns: new[] { "PatientId", "VisitId" });

        migrationBuilder.CreateIndex(
            name: "IX_ClinicalChartSummaryReadModels_FormId",
            table: "ClinicalChartSummaryReadModels",
            column: "FormId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "ClinicalChartSummaryReadModels");
    }
}
