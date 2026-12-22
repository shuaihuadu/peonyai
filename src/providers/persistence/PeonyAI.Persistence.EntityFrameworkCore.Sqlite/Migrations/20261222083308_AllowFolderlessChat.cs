using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PeonyAI.Persistence.EntityFrameworkCore.Sqlite.Migrations;

/// <inheritdoc />
public partial class _20261222083308_AllowFolderlessChat : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "folder_id",
            table: "tasks",
            type: "TEXT",
            nullable: true,
            comment: "文件夹标识",
            oldClrType: typeof(string),
            oldType: "TEXT",
            oldComment: "文件夹标识");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TEMP TABLE peony_folderless_chat_guard (
                folderless_count INTEGER CONSTRAINT no_folderless_tasks CHECK (folderless_count = 0)
            );
            INSERT INTO peony_folderless_chat_guard SELECT COUNT(*) FROM tasks WHERE folder_id IS NULL;
            DROP TABLE peony_folderless_chat_guard;
            """);

        migrationBuilder.AlterColumn<string>(
            name: "folder_id",
            table: "tasks",
            type: "TEXT",
            nullable: false,
            comment: "文件夹标识",
            oldClrType: typeof(string),
            oldType: "TEXT",
            oldNullable: true,
            oldComment: "文件夹标识");
    }
}
