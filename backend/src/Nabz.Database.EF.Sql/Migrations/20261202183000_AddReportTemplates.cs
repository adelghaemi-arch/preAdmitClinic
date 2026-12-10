/*
 File: backend/src/Nabz.Database.EF.Sql/Migrations/20261202183000_AddReportTemplates.cs
 Description: جدول قالب‌های گزارش قطعی EMR سطح کلینیک
 Parent Dependencies: NabzDbContext
 */

using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Nabz.Database.EF.Sql;

#nullable disable

namespace Nabz.Database.EF.Sql.Migrations;

[DbContext(typeof(NabzDbContext))]
[Migration("20261202183000_AddReportTemplates")]
public partial class AddReportTemplates : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ReportTemplates",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ClinicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Version = table.Column<int>(type: "int", nullable: false),
                Status = table.Column<int>(type: "int", nullable: false),
                DefinitionJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                CreatedByActor = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ReportTemplates", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ReportTemplates_ClinicId_Code_Version",
            table: "ReportTemplates",
            columns: new[] { "ClinicId", "Code", "Version" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ReportTemplates_ClinicId_Status",
            table: "ReportTemplates",
            columns: new[] { "ClinicId", "Status" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "ReportTemplates");
    }
}
