// Copyright (c) ShuaiHua Du. All rights reserved.

using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace PeonyAI.Storage.Migrations.PostgreSql;

/// <inheritdoc />
public partial class _20261209151839_InitialWorkspace : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "app_settings",
            columns: table => new
            {
                key = table.Column<string>(type: "text", nullable: false),
                value_json = table.Column<string>(type: "json", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_app_settings", x => x.key);
            });

        migrationBuilder.CreateTable(
            name: "custom_agents",
            columns: table => new
            {
                id = table.Column<string>(type: "text", nullable: false),
                name = table.Column<string>(type: "text", nullable: false),
                description = table.Column<string>(type: "text", nullable: false),
                accent_color = table.Column<string>(type: "text", nullable: false),
                model_provider_id = table.Column<string>(type: "text", nullable: true),
                model_id = table.Column<string>(type: "text", nullable: true),
                instructions = table.Column<string>(type: "text", nullable: false),
                skill_ids_json = table.Column<string>(type: "jsonb", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_custom_agents", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "folders",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "text", nullable: false),
                path = table.Column<string>(type: "text", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                path_hash = table.Column<string>(type: "text", nullable: true, computedColumnSql: "md5(path)", stored: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_folders", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "mcp_servers",
            columns: table => new
            {
                id = table.Column<string>(type: "text", nullable: false),
                name = table.Column<string>(type: "text", nullable: false),
                transport_type = table.Column<string>(type: "text", nullable: false),
                endpoint = table.Column<string>(type: "text", nullable: false),
                enabled = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_mcp_servers", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "model_providers",
            columns: table => new
            {
                id = table.Column<string>(type: "text", nullable: false),
                name = table.Column<string>(type: "text", nullable: false),
                provider_kind = table.Column<string>(type: "text", nullable: false),
                base_url = table.Column<string>(type: "text", nullable: true),
                default_model = table.Column<string>(type: "text", nullable: false),
                enabled = table.Column<bool>(type: "boolean", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                authentication_kind = table.Column<string>(type: "text", nullable: false, defaultValue: "ApiKey"),
                tenant_id = table.Column<string>(type: "text", nullable: true),
                subscription_id = table.Column<string>(type: "text", nullable: true),
                client_id = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_model_providers", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "profiles",
            columns: table => new
            {
                id = table.Column<string>(type: "text", nullable: false),
                name = table.Column<string>(type: "text", nullable: false),
                role = table.Column<string>(type: "text", nullable: false),
                tone = table.Column<string>(type: "text", nullable: false),
                bio = table.Column<string>(type: "text", nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_profiles", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "schedules",
            columns: table => new
            {
                id = table.Column<string>(type: "text", nullable: false),
                name = table.Column<string>(type: "text", nullable: false),
                cadence = table.Column<string>(type: "text", nullable: false),
                agent_id = table.Column<string>(type: "text", nullable: false),
                folder_id = table.Column<Guid>(type: "uuid", nullable: false),
                prompt = table.Column<string>(type: "text", nullable: false),
                enabled = table.Column<bool>(type: "boolean", nullable: false),
                last_run_summary = table.Column<string>(type: "text", nullable: true),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                time_zone_id = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_schedules", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "skill_paths",
            columns: table => new
            {
                id = table.Column<string>(type: "text", nullable: false),
                path = table.Column<string>(type: "text", nullable: false),
                enabled = table.Column<bool>(type: "boolean", nullable: false),
                built_in = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                path_hash = table.Column<string>(type: "text", nullable: true, computedColumnSql: "md5(path)", stored: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_skill_paths", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "tasks",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                folder_id = table.Column<Guid>(type: "uuid", nullable: false),
                title = table.Column<string>(type: "text", nullable: false),
                agent_id = table.Column<string>(type: "text", nullable: false),
                execution_mode = table.Column<string>(type: "text", nullable: false),
                status = table.Column<string>(type: "text", nullable: false),
                external_session_id = table.Column<string>(type: "text", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_tasks", x => x.id);
                table.ForeignKey(
                    name: "FK_tasks_folders_folder_id",
                    column: x => x.folder_id,
                    principalTable: "folders",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "schedule_runs",
            columns: table => new
            {
                id = table.Column<string>(type: "text", nullable: false),
                schedule_id = table.Column<string>(type: "text", nullable: false),
                status = table.Column<string>(type: "text", nullable: false),
                summary = table.Column<string>(type: "text", nullable: false),
                executed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_schedule_runs", x => x.id);
                table.ForeignKey(
                    name: "FK_schedule_runs_schedules_schedule_id",
                    column: x => x.schedule_id,
                    principalTable: "schedules",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "approvals",
            columns: table => new
            {
                id = table.Column<string>(type: "text", nullable: false),
                task_id = table.Column<Guid>(type: "uuid", nullable: false),
                title = table.Column<string>(type: "text", nullable: false),
                preview = table.Column<string>(type: "text", nullable: false),
                status = table.Column<string>(type: "text", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                resolved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_approvals", x => x.id);
                table.ForeignKey(
                    name: "FK_approvals_tasks_task_id",
                    column: x => x.task_id,
                    principalTable: "tasks",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "file_changes",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                task_id = table.Column<Guid>(type: "uuid", nullable: false),
                relative_path = table.Column<string>(type: "text", nullable: false),
                change_type = table.Column<string>(type: "text", nullable: false),
                backup_blob_path = table.Column<string>(type: "text", nullable: true),
                diff_json = table.Column<string>(type: "text", nullable: true),
                restored = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_file_changes", x => x.id);
                table.ForeignKey(
                    name: "FK_file_changes_tasks_task_id",
                    column: x => x.task_id,
                    principalTable: "tasks",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "task_events",
            columns: table => new
            {
                seq = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                task_id = table.Column<Guid>(type: "uuid", nullable: false),
                event_type = table.Column<string>(type: "text", nullable: false),
                payload_json = table.Column<string>(type: "json", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_task_events", x => x.seq);
                table.ForeignKey(
                    name: "FK_task_events_tasks_task_id",
                    column: x => x.task_id,
                    principalTable: "tasks",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_approvals_task_id",
            table: "approvals",
            column: "task_id");

        migrationBuilder.CreateIndex(
            name: "IX_file_changes_task_id",
            table: "file_changes",
            column: "task_id");

        migrationBuilder.CreateIndex(
            name: "IX_folders_path_hash",
            table: "folders",
            column: "path_hash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_schedule_runs_schedule_id",
            table: "schedule_runs",
            column: "schedule_id");

        migrationBuilder.CreateIndex(
            name: "IX_skill_paths_path_hash",
            table: "skill_paths",
            column: "path_hash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_task_events_task_seq",
            table: "task_events",
            columns: new[] { "task_id", "seq" });

        migrationBuilder.CreateIndex(
            name: "IX_tasks_folder_id",
            table: "tasks",
            column: "folder_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "app_settings");

        migrationBuilder.DropTable(
            name: "approvals");

        migrationBuilder.DropTable(
            name: "custom_agents");

        migrationBuilder.DropTable(
            name: "file_changes");

        migrationBuilder.DropTable(
            name: "mcp_servers");

        migrationBuilder.DropTable(
            name: "model_providers");

        migrationBuilder.DropTable(
            name: "profiles");

        migrationBuilder.DropTable(
            name: "schedule_runs");

        migrationBuilder.DropTable(
            name: "skill_paths");

        migrationBuilder.DropTable(
            name: "task_events");

        migrationBuilder.DropTable(
            name: "schedules");

        migrationBuilder.DropTable(
            name: "tasks");

        migrationBuilder.DropTable(
            name: "folders");
    }
}
