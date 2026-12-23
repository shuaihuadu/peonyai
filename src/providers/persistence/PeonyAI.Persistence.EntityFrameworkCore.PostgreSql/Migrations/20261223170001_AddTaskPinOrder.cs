using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PeonyAI.Persistence.EntityFrameworkCore.PostgreSql.Migrations;

/// <inheritdoc />
public partial class _20261223170001_AddTaskPinOrder : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<long>(
            name: "pin_order",
            table: "tasks",
            type: "bigint",
            nullable: true,
            comment: "置顶顺序");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "pin_order",
            table: "tasks");
    }
}
