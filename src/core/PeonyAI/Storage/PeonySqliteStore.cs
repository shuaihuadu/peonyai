// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 管理 Peony AI 本地 SQLite（WAL 模式）数据库初始化与全量持久化操作。
/// </summary>
/// <param name="databasePath">SQLite 数据库文件的绝对路径。</param>
public sealed class PeonySqliteStore(string databasePath) : IWorkspaceStore
{
    private const int CurrentSchemaVersion = 2;

    private readonly string _connectionString = new SqliteConnectionStringBuilder
    {
        DataSource = databasePath,
        Mode = SqliteOpenMode.ReadWriteCreate,
    }.ToString();

    /// <summary>
    /// 获取当前数据库文件路径。
    /// </summary>
    public string DatabasePath => databasePath;

    /// <summary>
    /// 初始化 WAL 模式、外键约束、核心表结构与默认初始数据。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>异步任务。</returns>
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        string? directory = Path.GetDirectoryName(this.DatabasePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await this.ArchiveIncompatibleLegacyDatabaseIfNeededAsync(cancellationToken).ConfigureAwait(false);

        await using SqliteConnection connection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            PRAGMA journal_mode = WAL;
            PRAGMA foreign_keys = ON;

            CREATE TABLE IF NOT EXISTS profiles (
                id TEXT PRIMARY KEY,
                name TEXT NOT NULL,
                role TEXT NOT NULL,
                tone TEXT NOT NULL,
                bio TEXT NOT NULL,
                is_active INTEGER NOT NULL DEFAULT 0,
                updated_at TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS model_providers (
                id TEXT PRIMARY KEY,
                name TEXT NOT NULL,
                provider_kind TEXT NOT NULL,
                base_url TEXT NULL,
                default_model TEXT NOT NULL,
                enabled INTEGER NOT NULL DEFAULT 1,
                updated_at TEXT NOT NULL,
                authentication_kind TEXT NOT NULL DEFAULT 'ApiKey',
                tenant_id TEXT NULL,
                subscription_id TEXT NULL,
                client_id TEXT NULL
            );

            CREATE TABLE IF NOT EXISTS custom_agents (
                id TEXT PRIMARY KEY,
                name TEXT NOT NULL,
                description TEXT NOT NULL,
                accent_color TEXT NOT NULL,
                model_provider_id TEXT NULL,
                model_id TEXT NULL,
                instructions TEXT NOT NULL,
                skill_ids_json TEXT NOT NULL,
                updated_at TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS folders (
                id TEXT PRIMARY KEY,
                name TEXT NOT NULL,
                path TEXT NOT NULL UNIQUE,
                created_at TEXT NOT NULL,
                updated_at TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS tasks (
                id TEXT PRIMARY KEY,
                folder_id TEXT NOT NULL,
                title TEXT NOT NULL,
                agent_id TEXT NOT NULL,
                execution_mode TEXT NOT NULL,
                status TEXT NOT NULL,
                external_session_id TEXT NULL,
                created_at TEXT NOT NULL,
                updated_at TEXT NOT NULL,
                FOREIGN KEY (folder_id) REFERENCES folders(id) ON DELETE CASCADE
            );

            CREATE TABLE IF NOT EXISTS task_events (
                seq INTEGER PRIMARY KEY AUTOINCREMENT,
                task_id TEXT NOT NULL,
                event_type TEXT NOT NULL,
                payload_json TEXT NOT NULL,
                created_at TEXT NOT NULL,
                FOREIGN KEY (task_id) REFERENCES tasks(id) ON DELETE CASCADE
            );

            CREATE INDEX IF NOT EXISTS ix_task_events_task_seq ON task_events(task_id, seq);

            CREATE TABLE IF NOT EXISTS file_changes (
                id TEXT PRIMARY KEY,
                task_id TEXT NOT NULL,
                relative_path TEXT NOT NULL,
                change_type TEXT NOT NULL,
                backup_blob_path TEXT NULL,
                diff_json TEXT NULL,
                restored INTEGER NOT NULL DEFAULT 0,
                created_at TEXT NOT NULL,
                FOREIGN KEY (task_id) REFERENCES tasks(id) ON DELETE CASCADE
            );

            CREATE TABLE IF NOT EXISTS approvals (
                id TEXT PRIMARY KEY,
                task_id TEXT NOT NULL,
                title TEXT NOT NULL,
                preview TEXT NOT NULL,
                status TEXT NOT NULL,
                created_at TEXT NOT NULL,
                resolved_at TEXT NULL,
                FOREIGN KEY (task_id) REFERENCES tasks(id) ON DELETE CASCADE
            );

            CREATE TABLE IF NOT EXISTS skill_paths (
                id TEXT PRIMARY KEY,
                path TEXT NOT NULL UNIQUE,
                enabled INTEGER NOT NULL DEFAULT 1,
                built_in INTEGER NOT NULL DEFAULT 0,
                created_at TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS mcp_servers (
                id TEXT PRIMARY KEY,
                name TEXT NOT NULL,
                transport_type TEXT NOT NULL,
                endpoint TEXT NOT NULL,
                enabled INTEGER NOT NULL DEFAULT 1,
                created_at TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS schedules (
                id TEXT PRIMARY KEY,
                name TEXT NOT NULL,
                cadence TEXT NOT NULL,
                agent_id TEXT NOT NULL,
                folder_id TEXT NOT NULL,
                prompt TEXT NOT NULL,
                enabled INTEGER NOT NULL DEFAULT 1,
                last_run_summary TEXT NULL,
                updated_at TEXT NOT NULL,
                time_zone_id TEXT NULL
            );

            CREATE TABLE IF NOT EXISTS schedule_runs (
                id TEXT PRIMARY KEY,
                schedule_id TEXT NOT NULL,
                status TEXT NOT NULL,
                summary TEXT NOT NULL,
                executed_at TEXT NOT NULL,
                FOREIGN KEY (schedule_id) REFERENCES schedules(id) ON DELETE CASCADE
            );

            CREATE TABLE IF NOT EXISTS app_settings (
                key TEXT PRIMARY KEY,
                value_json TEXT NOT NULL
            );

            PRAGMA user_version = 2;
            """;
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);

        await this.EnsureModelAuthenticationColumnsAsync(connection, cancellationToken).ConfigureAwait(false);
        await EnsureScheduleColumnsAsync(connection, cancellationToken).ConfigureAwait(false);
        await this.EnsureDefaultSeedDataAsync(connection, cancellationToken).ConfigureAwait(false);
    }

    private async Task EnsureModelAuthenticationColumnsAsync(SqliteConnection connection, CancellationToken cancellationToken)
    {
        HashSet<string> columns = new(StringComparer.OrdinalIgnoreCase);
        await using (SqliteCommand probe = connection.CreateCommand())
        {
            probe.CommandText = "PRAGMA table_info(model_providers);";
            await using SqliteDataReader reader = await probe.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                columns.Add(reader.GetString(1));
            }
        }

        foreach ((string name, string definition) in new[]
        {
            ("authentication_kind", "TEXT NOT NULL DEFAULT 'ApiKey'"),
            ("tenant_id", "TEXT NULL"),
            ("subscription_id", "TEXT NULL"),
            ("client_id", "TEXT NULL"),
        })
        {
            if (!columns.Contains(name))
            {
                await using SqliteCommand addColumn = connection.CreateCommand();
                addColumn.CommandText = $"ALTER TABLE model_providers ADD COLUMN {name} {definition};";
                await addColumn.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private static async Task EnsureScheduleColumnsAsync(SqliteConnection connection, CancellationToken cancellationToken)
    {
        HashSet<string> columns = new(StringComparer.OrdinalIgnoreCase);
        await using (SqliteCommand probe = connection.CreateCommand())
        {
            probe.CommandText = "PRAGMA table_info(schedules);";
            await using SqliteDataReader reader = await probe.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                columns.Add(reader.GetString(1));
            }
        }

        if (!columns.Contains("time_zone_id"))
        {
            await using SqliteCommand addColumn = connection.CreateCommand();
            addColumn.CommandText = "ALTER TABLE schedules ADD COLUMN time_zone_id TEXT NULL;";
            await addColumn.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task ArchiveIncompatibleLegacyDatabaseIfNeededAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(this.DatabasePath))
        {
            return;
        }

        bool needsArchive = false;
        await using (SqliteConnection probeConnection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false))
        {
            await using SqliteCommand versionCmd = probeConnection.CreateCommand();
            versionCmd.CommandText = "PRAGMA user_version;";
            long userVersion = Convert.ToInt64(await versionCmd.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) ?? 0L, CultureInfo.InvariantCulture);
            if (userVersion < CurrentSchemaVersion)
            {
                await using SqliteCommand tableCmd = probeConnection.CreateCommand();
                tableCmd.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table' AND name = 'tasks';";
                object? hasTasksTable = await tableCmd.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
                if (hasTasksTable is not null)
                {
                    bool hasFolderId = false;
                    await using SqliteCommand colCmd = probeConnection.CreateCommand();
                    colCmd.CommandText = "PRAGMA table_info(tasks);";
                    await using SqliteDataReader reader = await colCmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
                    while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                    {
                        if (string.Equals(reader.GetString(1), "folder_id", StringComparison.OrdinalIgnoreCase))
                        {
                            hasFolderId = true;
                            break;
                        }
                    }

                    needsArchive = !hasFolderId;
                }
            }
        }

        if (!needsArchive)
        {
            return;
        }

        SqliteConnection.ClearAllPools();
        string stamp = DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
        string backupBase = $"{this.DatabasePath}.legacy-{stamp}.bak";
        File.Move(this.DatabasePath, backupBase, overwrite: true);

        string walPath = $"{this.DatabasePath}-wal";
        if (File.Exists(walPath))
        {
            File.Move(walPath, $"{backupBase}-wal", overwrite: true);
        }

        string shmPath = $"{this.DatabasePath}-shm";
        if (File.Exists(shmPath))
        {
            File.Move(shmPath, $"{backupBase}-shm", overwrite: true);
        }
    }

    /// <summary>
    /// 列出所有本地用户信息。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>用户信息列表。</returns>
    public async Task<IReadOnlyList<UserProfile>> ListProfilesAsync(CancellationToken cancellationToken = default)
    {
        List<UserProfile> results = [];
        await using SqliteConnection connection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT id, name, role, tone, bio, is_active, updated_at FROM profiles ORDER BY is_active DESC, updated_at DESC";
        await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            results.Add(ReadProfile(reader));
        }

        return results;
    }

    /// <summary>
    /// 保存或更新一条本地用户信息，并在其为激活身份时自动取消其他身份的激活标记。
    /// </summary>
    /// <param name="profile">用户信息。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>保存后的用户信息。</returns>
    public async Task<UserProfile> UpsertProfileAsync(UserProfile profile, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profile);
        UserProfile updated = profile with { UpdatedAt = DateTimeOffset.UtcNow };

        await using SqliteConnection connection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteTransaction transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        if (updated.IsActive)
        {
            await using SqliteCommand clearActive = connection.CreateCommand();
            clearActive.Transaction = transaction;
            clearActive.CommandText = "UPDATE profiles SET is_active = 0";
            await clearActive.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        await using SqliteCommand upsert = connection.CreateCommand();
        upsert.Transaction = transaction;
        upsert.CommandText = """
            INSERT INTO profiles (id, name, role, tone, bio, is_active, updated_at)
            VALUES ($id, $name, $role, $tone, $bio, $active, $updated)
            ON CONFLICT(id) DO UPDATE SET
                name = excluded.name,
                role = excluded.role,
                tone = excluded.tone,
                bio = excluded.bio,
                is_active = excluded.is_active,
                updated_at = excluded.updated_at
            """;
        upsert.Parameters.AddWithValue("$id", updated.Id);
        upsert.Parameters.AddWithValue("$name", updated.Name);
        upsert.Parameters.AddWithValue("$role", updated.Role);
        upsert.Parameters.AddWithValue("$tone", updated.Tone);
        upsert.Parameters.AddWithValue("$bio", updated.Bio);
        upsert.Parameters.AddWithValue("$active", updated.IsActive ? 1 : 0);
        upsert.Parameters.AddWithValue("$updated", updated.UpdatedAt.ToString("O", CultureInfo.InvariantCulture));
        await upsert.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);

        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return updated;
    }

    /// <summary>
    /// 列出所有已配置的模型提供方。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>模型提供方列表。</returns>
    public async Task<IReadOnlyList<ModelProviderConfig>> ListModelProvidersAsync(CancellationToken cancellationToken = default)
    {
        List<ModelProviderConfig> results = [];
        await using SqliteConnection connection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT id, name, provider_kind, base_url, default_model, enabled, updated_at, authentication_kind, tenant_id, client_id, subscription_id FROM model_providers ORDER BY updated_at DESC";
        await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            results.Add(new ModelProviderConfig(
                reader.GetString(0),
                reader.GetString(1),
                Enum.Parse<ModelProviderType>(reader.GetString(2), ignoreCase: true),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.GetString(4),
                reader.GetInt64(5) == 1,
                DateTimeOffset.Parse(reader.GetString(6), CultureInfo.InvariantCulture))
            {
                AuthenticationMethod = Enum.Parse<ModelAuthenticationMethod>(reader.GetString(7), ignoreCase: true),
                TenantId = reader.IsDBNull(8) ? null : reader.GetString(8),
                ClientId = reader.IsDBNull(9) ? null : reader.GetString(9),
                SubscriptionId = reader.IsDBNull(10) ? null : reader.GetString(10),
            });
        }

        return results;
    }

    /// <summary>
    /// 新增或更新一个模型提供方配置。
    /// </summary>
    /// <param name="config">模型提供方配置。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>保存后的配置。</returns>
    public async Task<ModelProviderConfig> UpsertModelProviderAsync(ModelProviderConfig config, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(config);
        ModelProviderConfig updated = config with { UpdatedAt = DateTimeOffset.UtcNow };

        await using SqliteConnection connection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO model_providers (id, name, provider_kind, base_url, default_model, enabled, updated_at, authentication_kind, tenant_id, client_id, subscription_id)
            VALUES ($id, $name, $type, $baseUrl, $defaultModel, $enabled, $updated, $authenticationMethod, $tenantId, $clientId, $subscriptionId)
            ON CONFLICT(id) DO UPDATE SET
                name = excluded.name,
                provider_kind = excluded.provider_kind,
                base_url = excluded.base_url,
                default_model = excluded.default_model,
                enabled = excluded.enabled,
                updated_at = excluded.updated_at,
                authentication_kind = excluded.authentication_kind,
                tenant_id = excluded.tenant_id,
                client_id = excluded.client_id,
                subscription_id = excluded.subscription_id
            """;
        command.Parameters.AddWithValue("$id", updated.Id);
        command.Parameters.AddWithValue("$name", updated.Name);
        command.Parameters.AddWithValue("$type", updated.Type.ToString());
        command.Parameters.AddWithValue("$baseUrl", (object?)updated.BaseUrl ?? DBNull.Value);
        command.Parameters.AddWithValue("$defaultModel", updated.DefaultModel);
        command.Parameters.AddWithValue("$enabled", updated.Enabled ? 1 : 0);
        command.Parameters.AddWithValue("$authenticationMethod", updated.AuthenticationMethod.ToString());
        command.Parameters.AddWithValue("$tenantId", (object?)updated.TenantId ?? DBNull.Value);
        command.Parameters.AddWithValue("$clientId", (object?)updated.ClientId ?? DBNull.Value);
        command.Parameters.AddWithValue("$subscriptionId", (object?)updated.SubscriptionId ?? DBNull.Value);
        command.Parameters.AddWithValue("$updated", updated.UpdatedAt.ToString("O", CultureInfo.InvariantCulture));
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        return updated;
    }

    /// <summary>
    /// 删除指定模型提供方配置。
    /// </summary>
    /// <param name="providerId">提供方标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>是否删除了记录。</returns>
    public async Task<bool> DeleteModelProviderAsync(string providerId, CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "DELETE FROM model_providers WHERE id = $id";
        command.Parameters.AddWithValue("$id", providerId);
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) > 0;
    }

    /// <summary>
    /// 列出所有自定义智能体定义。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>自定义智能体列表。</returns>
    public async Task<IReadOnlyList<CustomAgentDefinition>> ListCustomAgentsAsync(CancellationToken cancellationToken = default)
    {
        List<CustomAgentDefinition> results = [];
        await using SqliteConnection connection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT id, name, description, accent_color, model_provider_id, model_id, instructions, skill_ids_json, updated_at FROM custom_agents ORDER BY updated_at DESC";
        await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            IReadOnlyList<string> skills = JsonSerializer.Deserialize<List<string>>(reader.GetString(7)) ?? [];
            results.Add(new CustomAgentDefinition(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetString(5),
                reader.GetString(6),
                skills,
                DateTimeOffset.Parse(reader.GetString(8), CultureInfo.InvariantCulture)));
        }

        return results;
    }

    /// <summary>
    /// 保存或更新自定义智能体定义。
    /// </summary>
    /// <param name="definition">自定义智能体定义。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>保存后的定义。</returns>
    public async Task<CustomAgentDefinition> UpsertCustomAgentAsync(CustomAgentDefinition definition, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(definition);
        CustomAgentDefinition updated = definition with { UpdatedAt = DateTimeOffset.UtcNow };

        await using SqliteConnection connection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO custom_agents (id, name, description, accent_color, model_provider_id, model_id, instructions, skill_ids_json, updated_at)
            VALUES ($id, $name, $desc, $color, $providerId, $modelId, $instructions, $skills, $updated)
            ON CONFLICT(id) DO UPDATE SET
                name = excluded.name,
                description = excluded.description,
                accent_color = excluded.accent_color,
                model_provider_id = excluded.model_provider_id,
                model_id = excluded.model_id,
                instructions = excluded.instructions,
                skill_ids_json = excluded.skill_ids_json,
                updated_at = excluded.updated_at
            """;
        command.Parameters.AddWithValue("$id", updated.Id);
        command.Parameters.AddWithValue("$name", updated.Name);
        command.Parameters.AddWithValue("$desc", updated.Description);
        command.Parameters.AddWithValue("$color", updated.AccentColor);
        command.Parameters.AddWithValue("$providerId", (object?)updated.ModelProviderId ?? DBNull.Value);
        command.Parameters.AddWithValue("$modelId", (object?)updated.ModelId ?? DBNull.Value);
        command.Parameters.AddWithValue("$instructions", updated.Instructions);
        command.Parameters.AddWithValue("$skills", JsonSerializer.Serialize(updated.SkillIds));
        command.Parameters.AddWithValue("$updated", updated.UpdatedAt.ToString("O", CultureInfo.InvariantCulture));
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        return updated;
    }

    /// <summary>
    /// 删除指定自定义智能体。
    /// </summary>
    /// <param name="agentId">智能体标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>是否删除了记录。</returns>
    public async Task<bool> DeleteCustomAgentAsync(string agentId, CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "DELETE FROM custom_agents WHERE id = $id";
        command.Parameters.AddWithValue("$id", agentId);
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) > 0;
    }

    /// <summary>
    /// 列出所有已绑定的本地文件夹。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>文件夹列表。</returns>
    public async Task<IReadOnlyList<FolderInfo>> ListFoldersAsync(CancellationToken cancellationToken = default)
    {
        List<FolderInfo> results = [];
        await using SqliteConnection connection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT id, name, path, created_at, updated_at FROM folders ORDER BY updated_at DESC";
        await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            results.Add(ReadFolder(reader));
        }

        return results;
    }

    /// <summary>
    /// 按标识获取单个文件夹信息。
    /// </summary>
    /// <param name="folderId">文件夹标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>文件夹信息；不存在时返回 <see langword="null"/>。</returns>
    public async Task<FolderInfo?> GetFolderAsync(Guid folderId, CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT id, name, path, created_at, updated_at FROM folders WHERE id = $id";
        command.Parameters.AddWithValue("$id", folderId.ToString("D"));
        await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? ReadFolder(reader) : null;
    }

    /// <summary>
    /// 绑定或更新一个本机文件夹。
    /// </summary>
    /// <param name="path">已规范化的目录绝对路径。</param>
    /// <param name="name">可选展示名称。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>保存后的文件夹信息。</returns>
    public async Task<FolderInfo> UpsertFolderAsync(string path, string? name = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        string fullPath = Path.GetFullPath(path);
        string displayName = string.IsNullOrWhiteSpace(name)
            ? Path.GetFileName(fullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
            : name.Trim();
        if (string.IsNullOrWhiteSpace(displayName))
        {
            displayName = fullPath;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        Guid id = Guid.CreateVersion7();

        await using SqliteConnection connection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO folders (id, name, path, created_at, updated_at)
            VALUES ($id, $name, $path, $created, $updated)
            ON CONFLICT(path) DO UPDATE SET name = excluded.name, updated_at = excluded.updated_at
            RETURNING id, name, path, created_at, updated_at
            """;
        command.Parameters.AddWithValue("$id", id.ToString("D"));
        command.Parameters.AddWithValue("$name", displayName);
        command.Parameters.AddWithValue("$path", fullPath);
        command.Parameters.AddWithValue("$created", now.ToString("O", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$updated", now.ToString("O", CultureInfo.InvariantCulture));

        await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false)
            ? ReadFolder(reader)
            : new FolderInfo(id, displayName, fullPath, now, now);
    }

    /// <summary>
    /// 移除指定文件夹绑定（不会删除磁盘文件）。
    /// </summary>
    /// <param name="folderId">文件夹标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>是否删除了记录。</returns>
    public async Task<bool> DeleteFolderAsync(Guid folderId, CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "DELETE FROM folders WHERE id = $id";
        command.Parameters.AddWithValue("$id", folderId.ToString("D"));
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) > 0;
    }

    /// <summary>
    /// 列出全部任务（按更新时间倒序）。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>任务列表。</returns>
    public async Task<IReadOnlyList<TaskRecord>> ListTasksAsync(CancellationToken cancellationToken = default)
    {
        List<TaskRecord> results = [];
        await using SqliteConnection connection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT id, folder_id, title, agent_id, execution_mode, status, external_session_id, created_at, updated_at FROM tasks ORDER BY updated_at DESC";
        await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            results.Add(ReadTask(reader));
        }

        return results;
    }

    /// <summary>
    /// 获取单个任务记录。
    /// </summary>
    /// <param name="taskId">任务标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>任务记录；不存在时返回 <see langword="null"/>。</returns>
    public async Task<TaskRecord?> GetTaskAsync(Guid taskId, CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT id, folder_id, title, agent_id, execution_mode, status, external_session_id, created_at, updated_at FROM tasks WHERE id = $id";
        command.Parameters.AddWithValue("$id", taskId.ToString("D"));
        await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? ReadTask(reader) : null;
    }

    /// <summary>
    /// 创建一条新任务记录。
    /// </summary>
    /// <param name="folderId">绑定文件夹标识。</param>
    /// <param name="title">任务标题。</param>
    /// <param name="agentId">智能体标识。</param>
    /// <param name="executionMode">协作模式。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>创建的任务记录。</returns>
    public async Task<TaskRecord> CreateTaskAsync(
        Guid folderId,
        string title,
        string agentId,
        ExecutionMode executionMode,
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        TaskRecord task = new(
            Guid.CreateVersion7(),
            folderId,
            title.Trim(),
            agentId,
            executionMode,
            "running",
            null,
            now,
            now);

        await using SqliteConnection connection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO tasks (id, folder_id, title, agent_id, execution_mode, status, external_session_id, created_at, updated_at)
            VALUES ($id, $folderId, $title, $agentId, $mode, $status, $sessionId, $created, $updated)
            """;
        command.Parameters.AddWithValue("$id", task.Id.ToString("D"));
        command.Parameters.AddWithValue("$folderId", task.FolderId.ToString("D"));
        command.Parameters.AddWithValue("$title", task.Title);
        command.Parameters.AddWithValue("$agentId", task.AgentId);
        command.Parameters.AddWithValue("$mode", task.ExecutionMode.ToString());
        command.Parameters.AddWithValue("$status", task.Status);
        command.Parameters.AddWithValue("$sessionId", DBNull.Value);
        command.Parameters.AddWithValue("$created", task.CreatedAt.ToString("O", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$updated", task.UpdatedAt.ToString("O", CultureInfo.InvariantCulture));
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        return task;
    }

    /// <summary>
    /// 更新任务状态与可选的外部会话标识。
    /// </summary>
    /// <param name="taskId">任务标识。</param>
    /// <param name="status">目标状态。</param>
    /// <param name="externalSessionId">可选外部会话标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>异步任务。</returns>
    public async Task UpdateTaskStateAsync(
        Guid taskId,
        string status,
        string? externalSessionId = null,
        CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            UPDATE tasks
            SET status = $status,
                external_session_id = COALESCE($sessionId, external_session_id),
                updated_at = $updated
            WHERE id = $id
            """;
        command.Parameters.AddWithValue("$id", taskId.ToString("D"));
        command.Parameters.AddWithValue("$status", status);
        command.Parameters.AddWithValue("$sessionId", (object?)externalSessionId ?? DBNull.Value);
        command.Parameters.AddWithValue("$updated", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// 向任务追加一条流式事件记录并返回自增序号。
    /// </summary>
    /// <param name="taskId">任务标识。</param>
    /// <param name="eventType">事件类型。</param>
    /// <param name="payloadJson">事件载荷 JSON。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>持久化的事件记录。</returns>
    public async Task<TaskEventRecord> AppendTaskEventAsync(
        Guid taskId,
        string eventType,
        string payloadJson,
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        await using SqliteConnection connection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO task_events (task_id, event_type, payload_json, created_at)
            VALUES ($taskId, $eventType, $payload, $created)
            RETURNING seq
            """;
        command.Parameters.AddWithValue("$taskId", taskId.ToString("D"));
        command.Parameters.AddWithValue("$eventType", eventType);
        command.Parameters.AddWithValue("$payload", payloadJson);
        command.Parameters.AddWithValue("$created", now.ToString("O", CultureInfo.InvariantCulture));
        object? scalar = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        long seq = Convert.ToInt64(scalar, CultureInfo.InvariantCulture);
        return new TaskEventRecord(seq, taskId, eventType, payloadJson, now);
    }

    /// <summary>
    /// 读取指定任务在给定序号之后的事件列表（用于历史恢复与 SSE 断线续传）。
    /// </summary>
    /// <param name="taskId">任务标识。</param>
    /// <param name="afterSeq">起始序号（不含）。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>按序号升序排列的事件列表。</returns>
    public async Task<IReadOnlyList<TaskEventRecord>> ListTaskEventsAsync(
        Guid taskId,
        long afterSeq = 0,
        CancellationToken cancellationToken = default)
    {
        List<TaskEventRecord> results = [];
        await using SqliteConnection connection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT seq, task_id, event_type, payload_json, created_at FROM task_events WHERE task_id = $taskId AND seq > $afterSeq ORDER BY seq ASC";
        command.Parameters.AddWithValue("$taskId", taskId.ToString("D"));
        command.Parameters.AddWithValue("$afterSeq", afterSeq);
        await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            results.Add(new TaskEventRecord(
                reader.GetInt64(0),
                Guid.Parse(reader.GetString(1)),
                reader.GetString(2),
                reader.GetString(3),
                DateTimeOffset.Parse(reader.GetString(4), CultureInfo.InvariantCulture)));
        }

        return results;
    }

    /// <summary>
    /// 列出所有配置的技能目录路径。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>技能目录路径列表。</returns>
    public async Task<IReadOnlyList<SkillPathRecord>> ListSkillPathsAsync(CancellationToken cancellationToken = default)
    {
        List<SkillPathRecord> results = [];
        await using SqliteConnection connection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT id, path, enabled, built_in, created_at FROM skill_paths ORDER BY built_in DESC, created_at ASC";
        await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            results.Add(new SkillPathRecord(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetInt64(2) == 1,
                reader.GetInt64(3) == 1,
                DateTimeOffset.Parse(reader.GetString(4), CultureInfo.InvariantCulture)));
        }

        return results;
    }

    /// <summary>
    /// 添加一个本地技能目录路径。
    /// </summary>
    /// <param name="path">技能目录路径。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>保存后的路径记录。</returns>
    public async Task<SkillPathRecord> AddSkillPathAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        SkillPathRecord record = new($"sp-{Guid.CreateVersion7():N}", path.Trim(), true, false, DateTimeOffset.UtcNow);

        await using SqliteConnection connection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO skill_paths (id, path, enabled, built_in, created_at)
            VALUES ($id, $path, 1, 0, $created)
            ON CONFLICT(path) DO UPDATE SET enabled = 1
            RETURNING id, path, enabled, built_in, created_at
            """;
        command.Parameters.AddWithValue("$id", record.Id);
        command.Parameters.AddWithValue("$path", record.Path);
        command.Parameters.AddWithValue("$created", record.CreatedAt.ToString("O", CultureInfo.InvariantCulture));
        await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        if (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            return new SkillPathRecord(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetInt64(2) == 1,
                reader.GetInt64(3) == 1,
                DateTimeOffset.Parse(reader.GetString(4), CultureInfo.InvariantCulture));
        }

        return record;
    }

    /// <summary>
    /// 更新技能目录路径的启用状态。
    /// </summary>
    /// <param name="id">路径标识。</param>
    /// <param name="enabled">目标状态。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>是否更新了记录。</returns>
    public async Task<bool> SetSkillPathEnabledAsync(string id, bool enabled, CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "UPDATE skill_paths SET enabled = $enabled WHERE id = $id";
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$enabled", enabled ? 1 : 0);
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) > 0;
    }

    /// <summary>
    /// 移除非内置的技能目录路径。
    /// </summary>
    /// <param name="id">路径标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>是否删除了记录。</returns>
    public async Task<bool> DeleteSkillPathAsync(string id, CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "DELETE FROM skill_paths WHERE id = $id AND built_in = 0";
        command.Parameters.AddWithValue("$id", id);
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) > 0;
    }

    /// <summary>
    /// 列出所有已配置的 MCP 服务。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>MCP 服务列表。</returns>
    public async Task<IReadOnlyList<McpServerDefinition>> ListMcpServersAsync(CancellationToken cancellationToken = default)
    {
        List<McpServerDefinition> results = [];
        await using SqliteConnection connection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT id, name, transport_type, endpoint, enabled, created_at FROM mcp_servers ORDER BY created_at DESC";
        await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            results.Add(new McpServerDefinition(
                reader.GetString(0),
                reader.GetString(1),
                Enum.Parse<McpTransportType>(reader.GetString(2), ignoreCase: true),
                reader.GetString(3),
                reader.GetInt64(4) == 1,
                DateTimeOffset.Parse(reader.GetString(5), CultureInfo.InvariantCulture)));
        }

        return results;
    }

    /// <summary>
    /// 保存或更新一个 MCP 服务定义。
    /// </summary>
    /// <param name="server">MCP 服务定义。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>保存后的定义。</returns>
    public async Task<McpServerDefinition> UpsertMcpServerAsync(McpServerDefinition server, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(server);
        await using SqliteConnection connection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO mcp_servers (id, name, transport_type, endpoint, enabled, created_at)
            VALUES ($id, $name, $type, $endpoint, $enabled, $created)
            ON CONFLICT(id) DO UPDATE SET
                name = excluded.name,
                transport_type = excluded.transport_type,
                endpoint = excluded.endpoint,
                enabled = excluded.enabled
            """;
        command.Parameters.AddWithValue("$id", server.Id);
        command.Parameters.AddWithValue("$name", server.Name);
        command.Parameters.AddWithValue("$type", server.TransportType.ToString());
        command.Parameters.AddWithValue("$endpoint", server.Endpoint);
        command.Parameters.AddWithValue("$enabled", server.Enabled ? 1 : 0);
        command.Parameters.AddWithValue("$created", server.CreatedAt.ToString("O", CultureInfo.InvariantCulture));
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        return server;
    }

    /// <summary>
    /// 删除指定 MCP 服务。
    /// </summary>
    /// <param name="id">服务标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>是否删除了记录。</returns>
    public async Task<bool> DeleteMcpServerAsync(string id, CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "DELETE FROM mcp_servers WHERE id = $id";
        command.Parameters.AddWithValue("$id", id);
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) > 0;
    }

    /// <summary>
    /// 列出所有定时任务计划。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>定时任务列表。</returns>
    public async Task<IReadOnlyList<ScheduleDefinition>> ListSchedulesAsync(CancellationToken cancellationToken = default)
    {
        List<ScheduleDefinition> results = [];
        await using SqliteConnection connection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT id, name, cadence, agent_id, folder_id, prompt, enabled, last_run_summary, updated_at, time_zone_id FROM schedules ORDER BY updated_at DESC";
        await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            results.Add(new ScheduleDefinition(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                Guid.Parse(reader.GetString(4)),
                reader.GetString(5),
                reader.GetInt64(6) == 1,
                reader.IsDBNull(7) ? null : reader.GetString(7),
                DateTimeOffset.Parse(reader.GetString(8), CultureInfo.InvariantCulture),
                reader.IsDBNull(9) ? null : reader.GetString(9)));
        }

        return results;
    }

    /// <summary>
    /// 保存或更新一条定时任务计划。
    /// </summary>
    /// <param name="schedule">定时任务定义。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>保存后的计划。</returns>
    public async Task<ScheduleDefinition> UpsertScheduleAsync(ScheduleDefinition schedule, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        ScheduleDefinition updated = schedule with { UpdatedAt = DateTimeOffset.UtcNow };

        await using SqliteConnection connection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO schedules (id, name, cadence, agent_id, folder_id, prompt, enabled, last_run_summary, updated_at, time_zone_id)
            VALUES ($id, $name, $cadence, $agentId, $folderId, $prompt, $enabled, $lastRun, $updated, $timeZoneId)
            ON CONFLICT(id) DO UPDATE SET
                name = excluded.name,
                cadence = excluded.cadence,
                agent_id = excluded.agent_id,
                folder_id = excluded.folder_id,
                prompt = excluded.prompt,
                enabled = excluded.enabled,
                last_run_summary = excluded.last_run_summary,
                updated_at = excluded.updated_at,
                time_zone_id = excluded.time_zone_id
            """;
        command.Parameters.AddWithValue("$id", updated.Id);
        command.Parameters.AddWithValue("$name", updated.Name);
        command.Parameters.AddWithValue("$cadence", updated.Cadence);
        command.Parameters.AddWithValue("$agentId", updated.AgentId);
        command.Parameters.AddWithValue("$folderId", updated.FolderId.ToString("D"));
        command.Parameters.AddWithValue("$prompt", updated.Prompt);
        command.Parameters.AddWithValue("$enabled", updated.Enabled ? 1 : 0);
        command.Parameters.AddWithValue("$lastRun", (object?)updated.LastRunSummary ?? DBNull.Value);
        command.Parameters.AddWithValue("$updated", updated.UpdatedAt.ToString("O", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$timeZoneId", string.IsNullOrWhiteSpace(updated.TimeZoneId) ? DBNull.Value : updated.TimeZoneId.Trim());
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        return updated;
    }

    /// <summary>
    /// 删除指定定时任务计划。
    /// </summary>
    /// <param name="id">定时任务标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>是否删除了记录。</returns>
    public async Task<bool> DeleteScheduleAsync(string id, CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "DELETE FROM schedules WHERE id = $id";
        command.Parameters.AddWithValue("$id", id);
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) > 0;
    }

    /// <summary>
    /// 写入一条定时任务执行历史并更新计划的最近运行摘要。
    /// </summary>
    /// <param name="scheduleId">定时任务标识。</param>
    /// <param name="status">执行状态。</param>
    /// <param name="summary">执行结果摘要。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>写入的执行记录。</returns>
    public async Task<ScheduleRunRecord> RecordScheduleRunAsync(
        string scheduleId,
        string status,
        string summary,
        CancellationToken cancellationToken = default)
    {
        ScheduleRunRecord run = new($"run-{Guid.CreateVersion7():N}", scheduleId, status, summary, DateTimeOffset.UtcNow);
        await using SqliteConnection connection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteTransaction transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        await using SqliteCommand insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = """
            INSERT INTO schedule_runs (id, schedule_id, status, summary, executed_at)
            VALUES ($id, $scheduleId, $status, $summary, $executedAt)
            """;
        insert.Parameters.AddWithValue("$id", run.Id);
        insert.Parameters.AddWithValue("$scheduleId", run.ScheduleId);
        insert.Parameters.AddWithValue("$status", run.Status);
        insert.Parameters.AddWithValue("$summary", run.Summary);
        insert.Parameters.AddWithValue("$executedAt", run.ExecutedAt.ToString("O", CultureInfo.InvariantCulture));
        await insert.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);

        await using SqliteCommand update = connection.CreateCommand();
        update.Transaction = transaction;
        update.CommandText = "UPDATE schedules SET last_run_summary = $summary, updated_at = $updated WHERE id = $id";
        update.Parameters.AddWithValue("$id", scheduleId);
        update.Parameters.AddWithValue("$summary", summary);
        update.Parameters.AddWithValue("$updated", run.ExecutedAt.ToString("O", CultureInfo.InvariantCulture));
        await update.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);

        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return run;
    }

    /// <summary>
    /// 列出最近的定时任务执行记录。
    /// </summary>
    /// <param name="limit">最大返回条数。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>按执行时间倒序排列的历史记录。</returns>
    public async Task<IReadOnlyList<ScheduleRunRecord>> ListScheduleRunsAsync(int limit = 50, CancellationToken cancellationToken = default)
    {
        List<ScheduleRunRecord> results = [];
        await using SqliteConnection connection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT id, schedule_id, status, summary, executed_at FROM schedule_runs ORDER BY executed_at DESC LIMIT $limit";
        command.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 200));
        await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            results.Add(new ScheduleRunRecord(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                DateTimeOffset.Parse(reader.GetString(4), CultureInfo.InvariantCulture)));
        }

        return results;
    }

    /// <summary>
    /// 写入一条文件变更与备份记录。
    /// </summary>
    /// <param name="record">文件变更记录。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>保存后的记录。</returns>
    public async Task<FileChangeRecord> RecordFileChangeAsync(FileChangeRecord record, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        await using SqliteConnection connection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO file_changes (id, task_id, relative_path, change_type, backup_blob_path, diff_json, restored, created_at)
            VALUES ($id, $taskId, $path, $type, $backup, $diff, $restored, $created)
            """;
        command.Parameters.AddWithValue("$id", record.Id.ToString("D"));
        command.Parameters.AddWithValue("$taskId", record.TaskId.ToString("D"));
        command.Parameters.AddWithValue("$path", record.RelativePath);
        command.Parameters.AddWithValue("$type", record.ChangeType.ToString());
        command.Parameters.AddWithValue("$backup", (object?)record.BackupBlobPath ?? DBNull.Value);
        command.Parameters.AddWithValue("$diff", (object?)record.DiffPreview ?? DBNull.Value);
        command.Parameters.AddWithValue("$restored", record.Restored ? 1 : 0);
        command.Parameters.AddWithValue("$created", record.CreatedAt.ToString("O", CultureInfo.InvariantCulture));
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        return record;
    }

    /// <summary>
    /// 列出指定任务的全部文件变更记录（按创建时间升序）。
    /// </summary>
    /// <param name="taskId">任务标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>文件变更列表。</returns>
    public async Task<IReadOnlyList<FileChangeRecord>> ListFileChangesAsync(Guid taskId, CancellationToken cancellationToken = default)
    {
        List<FileChangeRecord> results = [];
        await using SqliteConnection connection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT id, task_id, relative_path, change_type, backup_blob_path, diff_json, restored, created_at FROM file_changes WHERE task_id = $taskId ORDER BY created_at ASC";
        command.Parameters.AddWithValue("$taskId", taskId.ToString("D"));
        await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            results.Add(new FileChangeRecord(
                Guid.Parse(reader.GetString(0)),
                Guid.Parse(reader.GetString(1)),
                reader.GetString(2),
                Enum.Parse<FileChangeType>(reader.GetString(3), ignoreCase: true),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetString(5),
                reader.GetInt64(6) == 1,
                DateTimeOffset.Parse(reader.GetString(7), CultureInfo.InvariantCulture)));
        }

        return results;
    }

    /// <summary>
    /// 将指定文件变更记录标记为已恢复。
    /// </summary>
    /// <param name="changeId">变更记录标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>是否更新了记录。</returns>
    public async Task<bool> MarkFileChangeRestoredAsync(Guid changeId, CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "UPDATE file_changes SET restored = 1 WHERE id = $id";
        command.Parameters.AddWithValue("$id", changeId.ToString("D"));
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) > 0;
    }

    /// <summary>
    /// 读取指定键的本地应用配置 JSON。
    /// </summary>
    /// <param name="key">配置键。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>配置值 JSON；不存在时返回 <see langword="null"/>。</returns>
    public async Task<string?> GetSettingAsync(string key, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        await using SqliteConnection connection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT value_json FROM app_settings WHERE key = $key";
        command.Parameters.AddWithValue("$key", key);
        object? scalar = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return scalar is DBNull or null ? null : Convert.ToString(scalar, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// 保存或更新指定键的本地应用配置 JSON。
    /// </summary>
    /// <param name="key">配置键。</param>
    /// <param name="valueJson">配置值 JSON。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>异步任务。</returns>
    public async Task SetSettingAsync(string key, string valueJson, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        await using SqliteConnection connection = await this.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO app_settings (key, value_json)
            VALUES ($key, $val)
            ON CONFLICT(key) DO UPDATE SET value_json = excluded.value_json
            """;
        command.Parameters.AddWithValue("$key", key);
        command.Parameters.AddWithValue("$val", valueJson);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task EnsureDefaultSeedDataAsync(SqliteConnection connection, CancellationToken cancellationToken)
    {
        await using SqliteCommand countProfiles = connection.CreateCommand();
        countProfiles.CommandText = "SELECT COUNT(1) FROM profiles";
        long profileCount = Convert.ToInt64(await countProfiles.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false), CultureInfo.InvariantCulture);
        if (profileCount == 0)
        {
            string defaultName = string.IsNullOrWhiteSpace(Environment.UserName) ? "User" : Environment.UserName;
            await using SqliteCommand insertProfile = connection.CreateCommand();
            insertProfile.CommandText = """
                INSERT INTO profiles (id, name, role, tone, bio, is_active, updated_at)
                VALUES ('default-profile', $name, '个人用户', 'concise', '', 1, $updated)
                """;
            insertProfile.Parameters.AddWithValue("$name", defaultName);
            insertProfile.Parameters.AddWithValue("$updated", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
            await insertProfile.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        await using SqliteCommand countPaths = connection.CreateCommand();
        countPaths.CommandText = "SELECT COUNT(1) FROM skill_paths";
        long pathCount = Convert.ToInt64(await countPaths.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false), CultureInfo.InvariantCulture);
        if (pathCount == 0)
        {
            string defaultSkillDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                ".peonyai",
                "skills");
            await using SqliteCommand insertPath = connection.CreateCommand();
            insertPath.CommandText = """
                INSERT INTO skill_paths (id, path, enabled, built_in, created_at)
                VALUES ('default-skills', $path, 1, 1, $created)
                """;
            insertPath.Parameters.AddWithValue("$path", defaultSkillDir);
            insertPath.Parameters.AddWithValue("$created", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
            await insertPath.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<SqliteConnection> OpenConnectionAsync(CancellationToken cancellationToken)
    {
        SqliteConnection connection = new(this._connectionString);
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand pragma = connection.CreateCommand();
        pragma.CommandText = "PRAGMA foreign_keys = ON;";
        await pragma.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        return connection;
    }

    private static UserProfile ReadProfile(SqliteDataReader reader)
    {
        return new UserProfile(
            reader.GetString(0),
            reader.GetString(1),
            reader.GetString(2),
            reader.GetString(3),
            reader.GetString(4),
            reader.GetInt64(5) == 1,
            DateTimeOffset.Parse(reader.GetString(6), CultureInfo.InvariantCulture));
    }

    private static FolderInfo ReadFolder(SqliteDataReader reader)
    {
        return new FolderInfo(
            Guid.Parse(reader.GetString(0)),
            reader.GetString(1),
            reader.GetString(2),
            DateTimeOffset.Parse(reader.GetString(3), CultureInfo.InvariantCulture),
            DateTimeOffset.Parse(reader.GetString(4), CultureInfo.InvariantCulture));
    }

    private static TaskRecord ReadTask(SqliteDataReader reader)
    {
        return new TaskRecord(
            Guid.Parse(reader.GetString(0)),
            Guid.Parse(reader.GetString(1)),
            reader.GetString(2),
            reader.GetString(3),
            Enum.Parse<ExecutionMode>(reader.GetString(4), ignoreCase: true),
            reader.GetString(5),
            reader.IsDBNull(6) ? null : reader.GetString(6),
            DateTimeOffset.Parse(reader.GetString(7), CultureInfo.InvariantCulture),
            DateTimeOffset.Parse(reader.GetString(8), CultureInfo.InvariantCulture));
    }
}
