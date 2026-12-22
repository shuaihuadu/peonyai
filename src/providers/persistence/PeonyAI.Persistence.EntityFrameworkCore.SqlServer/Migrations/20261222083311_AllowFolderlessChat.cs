using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PeonyAI.Persistence.EntityFrameworkCore.SqlServer.Migrations;

/// <inheritdoc />
public partial class _20261222083311_AllowFolderlessChat : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<Guid>(
            name: "folder_id",
            table: "tasks",
            type: "uniqueidentifier",
            nullable: true,
            comment: "文件夹标识",
            oldClrType: typeof(Guid),
            oldType: "uniqueidentifier",
            oldComment: "文件夹标识");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (SELECT 1 FROM [tasks] WHERE [folder_id] IS NULL)
                THROW 51000, 'Cannot downgrade while folderless tasks exist.', 1;
            """);

        migrationBuilder.AlterColumn<Guid>(
            name: "folder_id",
            table: "tasks",
            type: "uniqueidentifier",
            nullable: false,
            comment: "文件夹标识",
            oldClrType: typeof(Guid),
            oldType: "uniqueidentifier",
            oldNullable: true,
            oldComment: "文件夹标识");
    }
}
