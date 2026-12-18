/*
 File: backend/src/Nabz.Database.EF.Sql/Migrations/20261216220000_FormChannelPointersAndVersioning.cs
 Description: clean-slate دامنه فرم + FormChannelPointers + FormVersion روی پاسخ
 Parent Dependencies: NabzDbContext
 */

using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nabz.Database.EF.Sql.Migrations
{
    /// <inheritdoc />
    public partial class FormChannelPointersAndVersioning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // پاک‌سازی کامل دامنه فرم — دادهٔ قدیمی پس از راه‌اندازی لازم نیست
            migrationBuilder.Sql("""
                DELETE FROM FormAnswers;
                DELETE FROM FormResponses;
                DELETE FROM PatientConceptValues;
                DELETE FROM FormItems;
                DELETE FROM FormSections;
                DELETE FROM FormDefinitions;
                """);

            migrationBuilder.AddColumn<int>(
                name: "FormVersion",
                table: "FormResponses",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "FormChannelPointers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClinicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    ActiveFormDefinitionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PreviewFormDefinitionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FormChannelPointers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FormChannelPointers_FormDefinitions_ActiveFormDefinitionId",
                        column: x => x.ActiveFormDefinitionId,
                        principalTable: "FormDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FormChannelPointers_FormDefinitions_PreviewFormDefinitionId",
                        column: x => x.PreviewFormDefinitionId,
                        principalTable: "FormDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FormChannelPointers_ClinicId_Kind_Code",
                table: "FormChannelPointers",
                columns: new[] { "ClinicId", "Kind", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FormChannelPointers_ActiveFormDefinitionId",
                table: "FormChannelPointers",
                column: "ActiveFormDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_FormChannelPointers_PreviewFormDefinitionId",
                table: "FormChannelPointers",
                column: "PreviewFormDefinitionId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "FormChannelPointers");
            migrationBuilder.DropColumn(name: "FormVersion", table: "FormResponses");
        }
    }
}
