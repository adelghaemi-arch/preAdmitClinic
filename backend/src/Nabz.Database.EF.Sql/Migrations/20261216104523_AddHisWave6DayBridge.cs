/*
 File: backend/src/Nabz.Database.EF.Sql/Migrations/20261216104523_AddHisWave6DayBridge.cs
 Description: موج ۶ — AppointmentStatus، ContractDayQuotas، DayVisitStations
 Parent Dependencies: NabzDbContext
 */

using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nabz.Database.EF.Sql.Migrations
{
    /// <inheritdoc />
    public partial class AddHisWave6DayBridge : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AppointmentStatus",
                table: "ContractMembers",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "unscheduled");

            migrationBuilder.CreateTable(
                name: "ContractDayQuotas",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ContractId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    TotalCap = table.Column<int>(type: "int", nullable: false),
                    GenderFilter = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    MinAge = table.Column<int>(type: "int", nullable: true),
                    MaxAge = table.Column<int>(type: "int", nullable: true),
                    FillFormula = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContractDayQuotas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ContractDayQuotas_CorporateContracts_ContractId",
                        column: x => x.ContractId,
                        principalTable: "CorporateContracts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DayVisitStations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClinicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PatientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VisitDate = table.Column<DateOnly>(type: "date", nullable: false),
                    RoomCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    TitleFa = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    StepOrder = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    CheckedInAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CalledAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CalledByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DayVisitStations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DayVisitStations_Clinics_ClinicId",
                        column: x => x.ClinicId,
                        principalTable: "Clinics",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.NoAction);
                    table.ForeignKey(
                        name: "FK_DayVisitStations_Patients_PatientId",
                        column: x => x.PatientId,
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.NoAction);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ContractDayQuotas_ContractId_Date",
                table: "ContractDayQuotas",
                columns: new[] { "ContractId", "Date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DayVisitStations_ClinicId_RoomCode_VisitDate_Status",
                table: "DayVisitStations",
                columns: new[] { "ClinicId", "RoomCode", "VisitDate", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_DayVisitStations_PatientId_VisitDate_StepOrder",
                table: "DayVisitStations",
                columns: new[] { "PatientId", "VisitDate", "StepOrder" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ContractDayQuotas");

            migrationBuilder.DropTable(
                name: "DayVisitStations");

            migrationBuilder.DropColumn(
                name: "AppointmentStatus",
                table: "ContractMembers");
        }
    }
}
