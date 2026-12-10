/*
 File: backend/src/Nabz.Database.EF.Sql/Migrations/20261210220000_AddHisPatientStaging.cs
 Description: جدول staging بیماران HIS قبل از اعمال به رستر
 Parent Dependencies: HisPatientStaging
 */

using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Nabz.Database.EF.Sql;

#nullable disable

namespace Nabz.Database.EF.Sql.Migrations;

[DbContext(typeof(NabzDbContext))]
[Migration("20261210220000_AddHisPatientStaging")]
public partial class AddHisPatientStaging : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "HisPatientStagings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ClinicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ExternalId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                HisInsuranceExternalId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                FirstName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                LastName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                NationalId = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                PhoneRaw = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                GenderRaw = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                BirthDateJalali = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                BirthDateGregorianRaw = table.Column<DateOnly>(type: "date", nullable: true),
                FatherName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                MaritalStatus = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                Department = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                JobCategory = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                PersonnelCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                BirthDate = table.Column<DateOnly>(type: "date", nullable: true),
                GenderNabz = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                MatchStatus = table.Column<int>(type: "int", nullable: false),
                MatchedPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                MatchedContractMemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                DiscrepancyJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                LastSyncedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                AppliedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_HisPatientStagings", x => x.Id);
                table.ForeignKey(
                    name: "FK_HisPatientStagings_Clinics_ClinicId",
                    column: x => x.ClinicId,
                    principalTable: "Clinics",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_HisPatientStagings_Persons_MatchedPersonId",
                    column: x => x.MatchedPersonId,
                    principalTable: "Persons",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_HisPatientStagings_ContractMembers_MatchedContractMemberId",
                    column: x => x.MatchedContractMemberId,
                    principalTable: "ContractMembers",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateIndex(
            name: "IX_HisPatientStagings_ClinicId_ExternalId",
            table: "HisPatientStagings",
            columns: new[] { "ClinicId", "ExternalId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_HisPatientStagings_ClinicId_HisInsuranceExternalId",
            table: "HisPatientStagings",
            columns: new[] { "ClinicId", "HisInsuranceExternalId" });

        migrationBuilder.CreateIndex(
            name: "IX_HisPatientStagings_MatchedPersonId",
            table: "HisPatientStagings",
            column: "MatchedPersonId");

        migrationBuilder.CreateIndex(
            name: "IX_HisPatientStagings_MatchedContractMemberId",
            table: "HisPatientStagings",
            column: "MatchedContractMemberId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.DropTable(name: "HisPatientStagings");
}
