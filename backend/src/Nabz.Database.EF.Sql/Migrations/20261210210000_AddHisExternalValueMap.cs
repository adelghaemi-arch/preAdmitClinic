/*
 File: backend/src/Nabz.Database.EF.Sql/Migrations/20261210210000_AddHisExternalValueMap.cs
 Description: جدول مپینگ مقدار خام HIS به کد نبض (جنسیت و …)
 Parent Dependencies: HisExternalValueMap
 */

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Nabz.Database.EF.Sql;

#nullable disable

namespace Nabz.Database.EF.Sql.Migrations;

[DbContext(typeof(NabzDbContext))]
[Migration("20261210210000_AddHisExternalValueMap")]
public partial class AddHisExternalValueMap : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "HisExternalValueMaps",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ClinicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                DomainKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                ExternalValue = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                NabzValue = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_HisExternalValueMaps", x => x.Id);
                table.ForeignKey(
                    name: "FK_HisExternalValueMaps_Clinics_ClinicId",
                    column: x => x.ClinicId,
                    principalTable: "Clinics",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_HisExternalValueMaps_ClinicId_DomainKey_ExternalValue",
            table: "HisExternalValueMaps",
            columns: new[] { "ClinicId", "DomainKey", "ExternalValue" },
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.DropTable(name: "HisExternalValueMaps");
}
