/*
 File: backend/src/Nabz.Database.EF.Sql/Migrations/20261212160000_AddUserUiPrefsJson.cs
 Description: ترجیحات UI کاربر (مقیاس فونت و …) روی Users
 Parent Dependencies: User
 */

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Nabz.Database.EF.Sql;

#nullable disable

namespace Nabz.Database.EF.Sql.Migrations;

[DbContext(typeof(NabzDbContext))]
[Migration("20261212160000_AddUserUiPrefsJson")]
public partial class AddUserUiPrefsJson : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "UiPrefsJson",
            table: "Users",
            type: "nvarchar(2000)",
            maxLength: 2000,
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "UiPrefsJson", table: "Users");
    }
}
