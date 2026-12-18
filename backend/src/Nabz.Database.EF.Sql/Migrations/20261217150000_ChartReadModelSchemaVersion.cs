/*
 File: backend/src/Nabz.Database.EF.Sql/Migrations/20261217150000_ChartReadModelSchemaVersion.cs
 Description: ستون SchemaVersion روی SpecialistChartReadModels
 Parent Dependencies: SpecialistChartReadModel
 */
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Nabz.Database.EF.Sql;

#nullable disable

namespace Nabz.Database.EF.Sql.Migrations;

[DbContext(typeof(NabzDbContext))]
[Migration("20261217150000_ChartReadModelSchemaVersion")]
public partial class ChartReadModelSchemaVersion : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "SchemaVersion",
            table: "SpecialistChartReadModels",
            type: "int",
            nullable: false,
            defaultValue: 0);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "SchemaVersion",
            table: "SpecialistChartReadModels");
    }
}
