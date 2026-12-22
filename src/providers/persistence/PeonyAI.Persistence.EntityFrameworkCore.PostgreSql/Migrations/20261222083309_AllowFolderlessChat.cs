using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PeonyAI.Persistence.EntityFrameworkCore.PostgreSql.Migrations;

/// <inheritdoc />
public partial class _20261222083309_AllowFolderlessChat : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<Guid>(
            name: "folder_id",
            table: "tasks",
            type: "uuid",
            nullable: true,
            comment: "文件夹标识",
            oldClrType: typeof(Guid),
            oldType: "uuid",
            oldComment: "文件夹标识");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DO $$ BEGIN
                IF EXISTS (SELECT 1 FROM tasks WHERE folder_id IS NULL) THEN
                    RAISE EXCEPTION 'Cannot downgrade while folderless tasks exist.';
                END IF;
            END $$;
            """);

        migrationBuilder.AlterColumn<Guid>(
            name: "folder_id",
            table: "tasks",
            type: "uuid",
            nullable: false,
            comment: "文件夹标识",
            oldClrType: typeof(Guid),
            oldType: "uuid",
            oldNullable: true,
            oldComment: "文件夹标识");
    }
}
