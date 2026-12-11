#nullable disable

namespace PeonyAI.Persistence.EntityFrameworkCore.PostgreSql.Migrations;

/// <inheritdoc />
public partial class _20261210113053_UseSnakeCaseNamingConvention : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_approvals_tasks_task_id",
            table: "approvals");

        migrationBuilder.DropForeignKey(
            name: "FK_file_changes_tasks_task_id",
            table: "file_changes");

        migrationBuilder.DropForeignKey(
            name: "FK_schedule_runs_schedules_schedule_id",
            table: "schedule_runs");

        migrationBuilder.DropForeignKey(
            name: "FK_task_events_tasks_task_id",
            table: "task_events");

        migrationBuilder.DropForeignKey(
            name: "FK_tasks_folders_folder_id",
            table: "tasks");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tasks",
            table: "tasks");

        migrationBuilder.DropPrimaryKey(
            name: "PK_task_events",
            table: "task_events");

        migrationBuilder.DropPrimaryKey(
            name: "PK_skill_paths",
            table: "skill_paths");

        migrationBuilder.DropPrimaryKey(
            name: "PK_schedules",
            table: "schedules");

        migrationBuilder.DropPrimaryKey(
            name: "PK_schedule_runs",
            table: "schedule_runs");

        migrationBuilder.DropPrimaryKey(
            name: "PK_profiles",
            table: "profiles");

        migrationBuilder.DropPrimaryKey(
            name: "PK_model_providers",
            table: "model_providers");

        migrationBuilder.DropPrimaryKey(
            name: "PK_mcp_servers",
            table: "mcp_servers");

        migrationBuilder.DropPrimaryKey(
            name: "PK_folders",
            table: "folders");

        migrationBuilder.DropPrimaryKey(
            name: "PK_file_changes",
            table: "file_changes");

        migrationBuilder.DropPrimaryKey(
            name: "PK_custom_agents",
            table: "custom_agents");

        migrationBuilder.DropPrimaryKey(
            name: "PK_approvals",
            table: "approvals");

        migrationBuilder.DropPrimaryKey(
            name: "PK_app_settings",
            table: "app_settings");

        migrationBuilder.RenameIndex(
            name: "IX_tasks_folder_id",
            table: "tasks",
            newName: "ix_tasks_folder_id");

        migrationBuilder.RenameIndex(
            name: "ix_task_events_task_seq",
            table: "task_events",
            newName: "ix_task_events_task_id_seq");

        migrationBuilder.RenameIndex(
            name: "IX_skill_paths_path",
            table: "skill_paths",
            newName: "ix_skill_paths_path");

        migrationBuilder.RenameIndex(
            name: "IX_schedule_runs_schedule_id",
            table: "schedule_runs",
            newName: "ix_schedule_runs_schedule_id");

        migrationBuilder.RenameIndex(
            name: "IX_folders_path",
            table: "folders",
            newName: "ix_folders_path");

        migrationBuilder.RenameIndex(
            name: "IX_file_changes_task_id",
            table: "file_changes",
            newName: "ix_file_changes_task_id");

        migrationBuilder.RenameIndex(
            name: "IX_approvals_task_id",
            table: "approvals",
            newName: "ix_approvals_task_id");

        migrationBuilder.AddPrimaryKey(
            name: "pk_tasks",
            table: "tasks",
            column: "id");

        migrationBuilder.AddPrimaryKey(
            name: "pk_task_events",
            table: "task_events",
            column: "seq");

        migrationBuilder.AddPrimaryKey(
            name: "pk_skill_paths",
            table: "skill_paths",
            column: "id");

        migrationBuilder.AddPrimaryKey(
            name: "pk_schedules",
            table: "schedules",
            column: "id");

        migrationBuilder.AddPrimaryKey(
            name: "pk_schedule_runs",
            table: "schedule_runs",
            column: "id");

        migrationBuilder.AddPrimaryKey(
            name: "pk_profiles",
            table: "profiles",
            column: "id");

        migrationBuilder.AddPrimaryKey(
            name: "pk_model_providers",
            table: "model_providers",
            column: "id");

        migrationBuilder.AddPrimaryKey(
            name: "pk_mcp_servers",
            table: "mcp_servers",
            column: "id");

        migrationBuilder.AddPrimaryKey(
            name: "pk_folders",
            table: "folders",
            column: "id");

        migrationBuilder.AddPrimaryKey(
            name: "pk_file_changes",
            table: "file_changes",
            column: "id");

        migrationBuilder.AddPrimaryKey(
            name: "pk_custom_agents",
            table: "custom_agents",
            column: "id");

        migrationBuilder.AddPrimaryKey(
            name: "pk_approvals",
            table: "approvals",
            column: "id");

        migrationBuilder.AddPrimaryKey(
            name: "pk_app_settings",
            table: "app_settings",
            column: "key");

        migrationBuilder.AddForeignKey(
            name: "fk_approvals_tasks_task_id",
            table: "approvals",
            column: "task_id",
            principalTable: "tasks",
            principalColumn: "id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "fk_file_changes_tasks_task_id",
            table: "file_changes",
            column: "task_id",
            principalTable: "tasks",
            principalColumn: "id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "fk_schedule_runs_schedules_schedule_id",
            table: "schedule_runs",
            column: "schedule_id",
            principalTable: "schedules",
            principalColumn: "id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "fk_task_events_tasks_task_id",
            table: "task_events",
            column: "task_id",
            principalTable: "tasks",
            principalColumn: "id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "fk_tasks_folders_folder_id",
            table: "tasks",
            column: "folder_id",
            principalTable: "folders",
            principalColumn: "id",
            onDelete: ReferentialAction.Cascade);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "fk_approvals_tasks_task_id",
            table: "approvals");

        migrationBuilder.DropForeignKey(
            name: "fk_file_changes_tasks_task_id",
            table: "file_changes");

        migrationBuilder.DropForeignKey(
            name: "fk_schedule_runs_schedules_schedule_id",
            table: "schedule_runs");

        migrationBuilder.DropForeignKey(
            name: "fk_task_events_tasks_task_id",
            table: "task_events");

        migrationBuilder.DropForeignKey(
            name: "fk_tasks_folders_folder_id",
            table: "tasks");

        migrationBuilder.DropPrimaryKey(
            name: "pk_tasks",
            table: "tasks");

        migrationBuilder.DropPrimaryKey(
            name: "pk_task_events",
            table: "task_events");

        migrationBuilder.DropPrimaryKey(
            name: "pk_skill_paths",
            table: "skill_paths");

        migrationBuilder.DropPrimaryKey(
            name: "pk_schedules",
            table: "schedules");

        migrationBuilder.DropPrimaryKey(
            name: "pk_schedule_runs",
            table: "schedule_runs");

        migrationBuilder.DropPrimaryKey(
            name: "pk_profiles",
            table: "profiles");

        migrationBuilder.DropPrimaryKey(
            name: "pk_model_providers",
            table: "model_providers");

        migrationBuilder.DropPrimaryKey(
            name: "pk_mcp_servers",
            table: "mcp_servers");

        migrationBuilder.DropPrimaryKey(
            name: "pk_folders",
            table: "folders");

        migrationBuilder.DropPrimaryKey(
            name: "pk_file_changes",
            table: "file_changes");

        migrationBuilder.DropPrimaryKey(
            name: "pk_custom_agents",
            table: "custom_agents");

        migrationBuilder.DropPrimaryKey(
            name: "pk_approvals",
            table: "approvals");

        migrationBuilder.DropPrimaryKey(
            name: "pk_app_settings",
            table: "app_settings");

        migrationBuilder.RenameIndex(
            name: "ix_tasks_folder_id",
            table: "tasks",
            newName: "IX_tasks_folder_id");

        migrationBuilder.RenameIndex(
            name: "ix_task_events_task_id_seq",
            table: "task_events",
            newName: "ix_task_events_task_seq");

        migrationBuilder.RenameIndex(
            name: "ix_skill_paths_path",
            table: "skill_paths",
            newName: "IX_skill_paths_path");

        migrationBuilder.RenameIndex(
            name: "ix_schedule_runs_schedule_id",
            table: "schedule_runs",
            newName: "IX_schedule_runs_schedule_id");

        migrationBuilder.RenameIndex(
            name: "ix_folders_path",
            table: "folders",
            newName: "IX_folders_path");

        migrationBuilder.RenameIndex(
            name: "ix_file_changes_task_id",
            table: "file_changes",
            newName: "IX_file_changes_task_id");

        migrationBuilder.RenameIndex(
            name: "ix_approvals_task_id",
            table: "approvals",
            newName: "IX_approvals_task_id");

        migrationBuilder.AddPrimaryKey(
            name: "PK_tasks",
            table: "tasks",
            column: "id");

        migrationBuilder.AddPrimaryKey(
            name: "PK_task_events",
            table: "task_events",
            column: "seq");

        migrationBuilder.AddPrimaryKey(
            name: "PK_skill_paths",
            table: "skill_paths",
            column: "id");

        migrationBuilder.AddPrimaryKey(
            name: "PK_schedules",
            table: "schedules",
            column: "id");

        migrationBuilder.AddPrimaryKey(
            name: "PK_schedule_runs",
            table: "schedule_runs",
            column: "id");

        migrationBuilder.AddPrimaryKey(
            name: "PK_profiles",
            table: "profiles",
            column: "id");

        migrationBuilder.AddPrimaryKey(
            name: "PK_model_providers",
            table: "model_providers",
            column: "id");

        migrationBuilder.AddPrimaryKey(
            name: "PK_mcp_servers",
            table: "mcp_servers",
            column: "id");

        migrationBuilder.AddPrimaryKey(
            name: "PK_folders",
            table: "folders",
            column: "id");

        migrationBuilder.AddPrimaryKey(
            name: "PK_file_changes",
            table: "file_changes",
            column: "id");

        migrationBuilder.AddPrimaryKey(
            name: "PK_custom_agents",
            table: "custom_agents",
            column: "id");

        migrationBuilder.AddPrimaryKey(
            name: "PK_approvals",
            table: "approvals",
            column: "id");

        migrationBuilder.AddPrimaryKey(
            name: "PK_app_settings",
            table: "app_settings",
            column: "key");

        migrationBuilder.AddForeignKey(
            name: "FK_approvals_tasks_task_id",
            table: "approvals",
            column: "task_id",
            principalTable: "tasks",
            principalColumn: "id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_file_changes_tasks_task_id",
            table: "file_changes",
            column: "task_id",
            principalTable: "tasks",
            principalColumn: "id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_schedule_runs_schedules_schedule_id",
            table: "schedule_runs",
            column: "schedule_id",
            principalTable: "schedules",
            principalColumn: "id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_task_events_tasks_task_id",
            table: "task_events",
            column: "task_id",
            principalTable: "tasks",
            principalColumn: "id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_tasks_folders_folder_id",
            table: "tasks",
            column: "folder_id",
            principalTable: "folders",
            principalColumn: "id",
            onDelete: ReferentialAction.Cascade);
    }
}
