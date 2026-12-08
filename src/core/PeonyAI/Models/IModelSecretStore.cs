// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Models;

/// <summary>
/// 在本地宿主进程内存中维护模型提供方的敏感凭据（由桌面端系统安全存储按需同步，不落盘）。
/// </summary>
public interface IModelSecretStore
{
    /// <summary>
    /// 设置或更新指定模型提供方的 API Key 或客户端密钥。
    /// </summary>
    /// <param name="providerId">模型提供方标识。</param>
    /// <param name="secret">凭据明文；为空时移除已存密钥。</param>
    void SetSecret(string providerId, string? secret);

    /// <summary>
    /// 获取指定模型提供方的 API Key 或客户端密钥。
    /// </summary>
    /// <param name="providerId">模型提供方标识。</param>
    /// <returns>对应的凭据；未配置时返回 <see langword="null"/>。</returns>
    string? GetSecret(string providerId);

    /// <summary>
    /// 检查指定模型提供方是否已在内存中配置密钥。
    /// </summary>
    /// <param name="providerId">模型提供方标识。</param>
    /// <returns>存在非空密钥时返回 <see langword="true"/>。</returns>
    bool HasSecret(string providerId);
}
