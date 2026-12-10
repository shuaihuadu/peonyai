// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>键值型应用配置存储契约。</summary>
public interface IAppSettingsStore
{
    /// <summary>读取指定键的本地应用配置 JSON。</summary>
    /// <param name="key">配置键。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>配置值 JSON；不存在时返回 <see langword="null"/>。</returns>
    Task<string?> GetSettingAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>保存或更新指定键的本地应用配置 JSON。</summary>
    /// <param name="key">配置键。</param>
    /// <param name="valueJson">配置值 JSON。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>异步任务。</returns>
    Task SetSettingAsync(string key, string valueJson, CancellationToken cancellationToken = default);
}
