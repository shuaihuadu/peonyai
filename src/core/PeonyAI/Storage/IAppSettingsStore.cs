// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Storage;

/// <summary>键值型应用配置存储契约。</summary>
public interface IAppSettingsStore
{
    /// <inheritdoc cref="PeonySqliteStore.GetSettingAsync" />
    Task<string?> GetSettingAsync(string key, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="PeonySqliteStore.SetSettingAsync" />
    Task SetSettingAsync(string key, string valueJson, CancellationToken cancellationToken = default);
}
