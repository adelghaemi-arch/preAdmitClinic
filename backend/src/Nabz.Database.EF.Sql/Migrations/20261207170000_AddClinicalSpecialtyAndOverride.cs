/*
 File: backend/src/Nabz.Database.EF.Sql/Migrations/20261207170000_AddClinicalSpecialtyAndOverride.cs
 Description: SpecialtyCode کاربر، SpecialtyTagsJson فرم، IncludeAudienceHidden پاسخ بالینی
 Parent Dependencies: FormDefinition, FormResponse, User
 */

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Nabz.Database.EF.Sql;

#nullable disable

namespace Nabz.Database.EF.Sql.Migrations;

[DbContext(typeof(NabzDbContext))]
[Migration("20261207170000_AddClinicalSpecialtyAndOverride")]
public partial class AddClinicalSpecialtyAndOverride : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "SpecialtyCode",
            table: "Users",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "SpecialtyTagsJson",
            table: "FormDefinitions",
            type: "nvarchar(max)",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "IncludeAudienceHidden",
            table: "FormResponses",
            type: "bit",
            nullable: false,
            defaultValue: false);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "SpecialtyCode", table: "Users");
        migrationBuilder.DropColumn(name: "SpecialtyTagsJson", table: "FormDefinitions");
        migrationBuilder.DropColumn(name: "IncludeAudienceHidden", table: "FormResponses");
    }
}
