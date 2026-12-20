using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PeonyAI.Persistence.EntityFrameworkCore.SqlServer.Migrations;

/// <inheritdoc />
public partial class _20261220140906_InitialWorkspace : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "app_settings",
            columns: table => new
            {
                key = table.Column<string>(type: "nvarchar(450)", nullable: false, comment: "设置键"),
                value = table.Column<string>(type: "json", nullable: false, comment: "设置内容")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_app_settings", x => x.key);
            },
            comment: "应用设置");

        migrationBuilder.CreateTable(
            name: "custom_agents",
            columns: table => new
            {
                id = table.Column<string>(type: "nvarchar(450)", nullable: false, comment: "智能体标识"),
                name = table.Column<string>(type: "nvarchar(max)", nullable: false, comment: "展示名称"),
                description = table.Column<string>(type: "nvarchar(max)", nullable: false, comment: "简介"),
                accent_color = table.Column<string>(type: "nvarchar(max)", nullable: false, comment: "标识配色"),
                model_provider_id = table.Column<string>(type: "nvarchar(max)", nullable: true, comment: "模型提供方标识"),
                model_id = table.Column<string>(type: "nvarchar(max)", nullable: true, comment: "模型名称"),
                instructions = table.Column<string>(type: "nvarchar(max)", nullable: false, comment: "工作说明"),
                skill_ids = table.Column<string>(type: "json", nullable: false, comment: "启用的技能标识"),
                updated_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false, comment: "更新时间")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_custom_agents", x => x.id);
            },
            comment: "用户自定义智能体");

        migrationBuilder.CreateTable(
            name: "folders",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, comment: "文件夹标识"),
                name = table.Column<string>(type: "nvarchar(max)", nullable: false, comment: "展示名称"),
                path = table.Column<string>(type: "nvarchar(450)", nullable: false, comment: "绝对路径"),
                created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false, comment: "创建时间"),
                updated_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false, comment: "更新时间")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_folders", x => x.id);
            },
            comment: "绑定的本机文件夹");

        migrationBuilder.CreateTable(
            name: "mcp_servers",
            columns: table => new
            {
                id = table.Column<string>(type: "nvarchar(450)", nullable: false, comment: "服务标识"),
                name = table.Column<string>(type: "nvarchar(max)", nullable: false, comment: "展示名称"),
                transport_type = table.Column<string>(type: "nvarchar(max)", nullable: false, comment: "传输类型"),
                endpoint = table.Column<string>(type: "nvarchar(max)", nullable: false, comment: "命令或服务地址"),
                enabled = table.Column<bool>(type: "bit", nullable: false, comment: "是否启用"),
                created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false, comment: "创建时间")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_mcp_servers", x => x.id);
            },
            comment: "MCP 服务配置");

        migrationBuilder.CreateTable(
            name: "model_providers",
            columns: table => new
            {
                id = table.Column<string>(type: "nvarchar(450)", nullable: false, comment: "提供方标识"),
                name = table.Column<string>(type: "nvarchar(max)", nullable: false, comment: "展示名称"),
                api_format = table.Column<string>(type: "nvarchar(max)", nullable: false, comment: "协议类型"),
                endpoint_type = table.Column<string>(type: "nvarchar(max)", nullable: false, comment: "服务端点类型"),
                base_url = table.Column<string>(type: "nvarchar(max)", nullable: true, comment: "服务端点"),
                default_model = table.Column<string>(type: "nvarchar(max)", nullable: false, comment: "默认模型"),
                enabled = table.Column<bool>(type: "bit", nullable: false, comment: "是否启用"),
                updated_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false, comment: "更新时间"),
                authentication_method = table.Column<string>(type: "nvarchar(max)", nullable: false, comment: "认证方式"),
                tenant_id = table.Column<string>(type: "nvarchar(max)", nullable: true, comment: "Entra ID 租户标识"),
                subscription_id = table.Column<string>(type: "nvarchar(max)", nullable: true, comment: "Azure CLI 订阅标识"),
                client_id = table.Column<string>(type: "nvarchar(max)", nullable: true, comment: "Entra ID 应用标识")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_model_providers", x => x.id);
            },
            comment: "模型提供方配置，不含密钥");

        migrationBuilder.CreateTable(
            name: "profiles",
            columns: table => new
            {
                id = table.Column<string>(type: "nvarchar(450)", nullable: false, comment: "资料标识"),
                name = table.Column<string>(type: "nvarchar(max)", nullable: false, comment: "用户称呼"),
                role = table.Column<string>(type: "nvarchar(max)", nullable: false, comment: "用户身份"),
                tone = table.Column<string>(type: "nvarchar(max)", nullable: false, comment: "沟通风格"),
                bio = table.Column<string>(type: "nvarchar(max)", nullable: false, comment: "背景说明"),
                is_active = table.Column<bool>(type: "bit", nullable: false, comment: "是否为当前身份"),
                updated_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false, comment: "更新时间")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_profiles", x => x.id);
            },
            comment: "本机用户资料");

        migrationBuilder.CreateTable(
            name: "schedules",
            columns: table => new
            {
                id = table.Column<string>(type: "nvarchar(450)", nullable: false, comment: "计划标识"),
                name = table.Column<string>(type: "nvarchar(max)", nullable: false, comment: "任务名称"),
                trigger_kind = table.Column<int>(type: "int", nullable: false, comment: "触发器类型"),
                trigger_time = table.Column<TimeOnly>(type: "time", nullable: true, comment: "本地执行时间"),
                trigger_date = table.Column<DateOnly>(type: "date", nullable: true, comment: "本地执行日期"),
                trigger_weekday_mask = table.Column<int>(type: "int", nullable: true, comment: "执行星期掩码"),
                trigger_day_of_month = table.Column<int>(type: "int", nullable: true, comment: "每月执行日期"),
                trigger_start_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true, comment: "间隔起算时刻"),
                trigger_interval_minutes = table.Column<int>(type: "int", nullable: true, comment: "执行间隔分钟数"),
                agent_id = table.Column<string>(type: "nvarchar(max)", nullable: false, comment: "智能体标识"),
                folder_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, comment: "目标文件夹标识"),
                prompt = table.Column<string>(type: "nvarchar(max)", nullable: false, comment: "执行内容"),
                enabled = table.Column<bool>(type: "bit", nullable: false, comment: "是否启用"),
                last_run_summary = table.Column<string>(type: "nvarchar(max)", nullable: true, comment: "最近执行摘要"),
                updated_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false, comment: "更新时间"),
                time_zone_id = table.Column<string>(type: "nvarchar(max)", nullable: true, comment: "IANA 时区标识")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_schedules", x => x.id);
            },
            comment: "定时任务计划");

        migrationBuilder.CreateTable(
            name: "skill_paths",
            columns: table => new
            {
                id = table.Column<string>(type: "nvarchar(450)", nullable: false, comment: "目录记录标识"),
                path = table.Column<string>(type: "nvarchar(450)", nullable: false, comment: "目录路径"),
                enabled = table.Column<bool>(type: "bit", nullable: false, comment: "是否启用扫描"),
                built_in = table.Column<bool>(type: "bit", nullable: false, comment: "是否为默认目录"),
                created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false, comment: "创建时间")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_skill_paths", x => x.id);
            },
            comment: "技能目录配置");

        migrationBuilder.CreateTable(
            name: "tasks",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, comment: "任务标识"),
                folder_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, comment: "文件夹标识"),
                title = table.Column<string>(type: "nvarchar(max)", nullable: false, comment: "任务标题"),
                agent_id = table.Column<string>(type: "nvarchar(max)", nullable: false, comment: "智能体标识"),
                execution_mode = table.Column<string>(type: "nvarchar(max)", nullable: false, comment: "协作模式"),
                status = table.Column<string>(type: "nvarchar(max)", nullable: false, comment: "任务状态"),
                external_session_id = table.Column<string>(type: "nvarchar(max)", nullable: true, comment: "外部运行时会话标识"),
                created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false, comment: "创建时间"),
                updated_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false, comment: "更新时间")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_tasks", x => x.id);
                table.ForeignKey(
                    name: "fk_tasks_folders_folder_id",
                    column: x => x.folder_id,
                    principalTable: "folders",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            },
            comment: "任务主记录");

        migrationBuilder.CreateTable(
            name: "schedule_runs",
            columns: table => new
            {
                id = table.Column<string>(type: "nvarchar(450)", nullable: false, comment: "执行记录标识"),
                schedule_id = table.Column<string>(type: "nvarchar(450)", nullable: false, comment: "计划标识"),
                task_id = table.Column<Guid>(type: "uniqueidentifier", nullable: true, comment: "关联任务标识"),
                status = table.Column<string>(type: "nvarchar(max)", nullable: false, comment: "执行状态"),
                summary = table.Column<string>(type: "nvarchar(max)", nullable: false, comment: "结果摘要"),
                executed_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false, comment: "执行时间")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_schedule_runs", x => x.id);
                table.ForeignKey(
                    name: "fk_schedule_runs_schedules_schedule_id",
                    column: x => x.schedule_id,
                    principalTable: "schedules",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            },
            comment: "定时任务执行历史");

        migrationBuilder.CreateTable(
            name: "approvals",
            columns: table => new
            {
                id = table.Column<string>(type: "nvarchar(450)", nullable: false, comment: "审批标识"),
                task_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, comment: "任务标识"),
                title = table.Column<string>(type: "nvarchar(max)", nullable: false, comment: "审批标题"),
                preview = table.Column<string>(type: "nvarchar(max)", nullable: false, comment: "审批预览"),
                status = table.Column<string>(type: "nvarchar(max)", nullable: false, comment: "审批状态"),
                created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false, comment: "创建时间"),
                resolved_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true, comment: "处理时间")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_approvals", x => x.id);
                table.ForeignKey(
                    name: "fk_approvals_tasks_task_id",
                    column: x => x.task_id,
                    principalTable: "tasks",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            },
            comment: "任务审批记录");

        migrationBuilder.CreateTable(
            name: "file_changes",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, comment: "变更标识"),
                task_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, comment: "任务标识"),
                relative_path = table.Column<string>(type: "nvarchar(max)", nullable: false, comment: "相对路径"),
                change_type = table.Column<string>(type: "nvarchar(max)", nullable: false, comment: "变更类型"),
                backup_blob_path = table.Column<string>(type: "nvarchar(max)", nullable: true, comment: "备份文件路径"),
                diff_preview = table.Column<string>(type: "nvarchar(max)", nullable: true, comment: "文本差异摘要"),
                restored = table.Column<bool>(type: "bit", nullable: false, comment: "是否已恢复"),
                created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false, comment: "创建时间")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_file_changes", x => x.id);
                table.ForeignKey(
                    name: "fk_file_changes_tasks_task_id",
                    column: x => x.task_id,
                    principalTable: "tasks",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            },
            comment: "文件变更与恢复记录");

        migrationBuilder.CreateTable(
            name: "task_events",
            columns: table => new
            {
                seq = table.Column<long>(type: "bigint", nullable: false, comment: "事件序号")
                    .Annotation("SqlServer:Identity", "1, 1"),
                task_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, comment: "任务标识"),
                event_type = table.Column<string>(type: "nvarchar(max)", nullable: false, comment: "事件类型"),
                payload = table.Column<string>(type: "json", nullable: false, comment: "事件载荷"),
                created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false, comment: "记录时间")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_task_events", x => x.seq);
                table.ForeignKey(
                    name: "fk_task_events_tasks_task_id",
                    column: x => x.task_id,
                    principalTable: "tasks",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            },
            comment: "任务流式事件");

        migrationBuilder.CreateIndex(
            name: "ix_approvals_task_id",
            table: "approvals",
            column: "task_id");

        migrationBuilder.CreateIndex(
            name: "ix_file_changes_task_id",
            table: "file_changes",
            column: "task_id");

        migrationBuilder.CreateIndex(
            name: "ix_folders_path",
            table: "folders",
            column: "path",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_schedule_runs_schedule_id",
            table: "schedule_runs",
            column: "schedule_id");

        migrationBuilder.CreateIndex(
            name: "ix_skill_paths_path",
            table: "skill_paths",
            column: "path",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_task_events_task_id_seq",
            table: "task_events",
            columns: new[] { "task_id", "seq" });

        migrationBuilder.CreateIndex(
            name: "ix_tasks_folder_id",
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
