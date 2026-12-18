using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nabz.Database.EF.Sql.Migrations
{
    /// <inheritdoc />
    public partial class ChartOpenIndexesAndReadModel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PatientPhotos_PatientId",
                table: "PatientPhotos");

            migrationBuilder.DropIndex(
                name: "IX_IntakeDocumentGroups_PatientId",
                table: "IntakeDocumentGroups");

            migrationBuilder.DropIndex(
                name: "IX_IntakeDocumentFiles_GroupId",
                table: "IntakeDocumentFiles");

            migrationBuilder.DropIndex(
                name: "IX_GpsPoints_PatientId",
                table: "GpsPoints");

            migrationBuilder.AlterColumn<string>(
                name: "FormCode",
                table: "FormResponses",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.CreateTable(
                name: "SpecialistChartReadModels",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PatientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClinicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChartJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    BuiltAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SpecialistChartReadModels", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SpecialistChartReadModels_Patients_PatientId",
                        column: x => x.PatientId,
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PatientPhotos_Patient_Kind_Deleted",
                table: "PatientPhotos",
                columns: new[] { "PatientId", "Kind", "DeletedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_IntakeDocumentGroups_Patient_UploadedAt",
                table: "IntakeDocumentGroups",
                columns: new[] { "PatientId", "UploadedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_IntakeDocumentFiles_Group_Active",
                table: "IntakeDocumentFiles",
                column: "GroupId",
                filter: "[DeletedAt] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_GpsPoints_Patient_CapturedAt",
                table: "GpsPoints",
                columns: new[] { "PatientId", "CapturedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_FormResponses_Preadmit_Patient_Code_Status",
                table: "FormResponses",
                columns: new[] { "PatientId", "FormCode", "Status" },
                filter: "[AuthorUserId] IS NULL AND [VisitId] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_FormResponses_Preadmit_Patient_Status",
                table: "FormResponses",
                columns: new[] { "PatientId", "Status" },
                filter: "[AuthorUserId] IS NULL AND [VisitId] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_SpecialistChartReadModels_PatientId",
                table: "SpecialistChartReadModels",
                column: "PatientId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SpecialistChartReadModels");

            migrationBuilder.DropIndex(
                name: "IX_PatientPhotos_Patient_Kind_Deleted",
                table: "PatientPhotos");

            migrationBuilder.DropIndex(
                name: "IX_IntakeDocumentGroups_Patient_UploadedAt",
                table: "IntakeDocumentGroups");

            migrationBuilder.DropIndex(
                name: "IX_IntakeDocumentFiles_Group_Active",
                table: "IntakeDocumentFiles");

            migrationBuilder.DropIndex(
                name: "IX_GpsPoints_Patient_CapturedAt",
                table: "GpsPoints");

            migrationBuilder.DropIndex(
                name: "IX_FormResponses_Preadmit_Patient_Code_Status",
                table: "FormResponses");

            migrationBuilder.DropIndex(
                name: "IX_FormResponses_Preadmit_Patient_Status",
                table: "FormResponses");

            migrationBuilder.AlterColumn<string>(
                name: "FormCode",
                table: "FormResponses",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(128)",
                oldMaxLength: 128);

            migrationBuilder.CreateIndex(
                name: "IX_PatientPhotos_PatientId",
                table: "PatientPhotos",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_IntakeDocumentGroups_PatientId",
                table: "IntakeDocumentGroups",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_IntakeDocumentFiles_GroupId",
                table: "IntakeDocumentFiles",
                column: "GroupId");

            migrationBuilder.CreateIndex(
                name: "IX_GpsPoints_PatientId",
                table: "GpsPoints",
                column: "PatientId");
        }
    }
}
