/*
 File: backend/src/Nabz.Database.EF.Sql/Migrations/20261217140000_AddStaffNotices.cs
 Description: جدول اعلان داخلی ادمین کلینیک / ادمین کل
 Parent Dependencies: NabzDbContext
 */

using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nabz.Database.EF.Sql.Migrations;

/// <inheritdoc />
public partial class AddStaffNotices : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "StaffNotices",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ClinicId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                PatientId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Kind = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Body = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                AudienceRoles = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Acknowledged = table.Column<bool>(type: "bit", nullable: false),
                AcknowledgedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                AcknowledgedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StaffNotices", x => x.Id);
                table.ForeignKey(
                    name: "FK_StaffNotices_Clinics_ClinicId",
                    column: x => x.ClinicId,
                    principalTable: "Clinics",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_StaffNotices_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateIndex(
            name: "IX_StaffNotices_Acknowledged_CreatedAt",
            table: "StaffNotices",
            columns: new[] { "Acknowledged", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_StaffNotices_ClinicId",
            table: "StaffNotices",
            column: "ClinicId");

        migrationBuilder.CreateIndex(
            name: "IX_StaffNotices_Kind_PatientId_Acknowledged",
            table: "StaffNotices",
            columns: new[] { "Kind", "PatientId", "Acknowledged" });

        migrationBuilder.CreateIndex(
            name: "IX_StaffNotices_PatientId",
            table: "StaffNotices",
            column: "PatientId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "StaffNotices");
    }
}
