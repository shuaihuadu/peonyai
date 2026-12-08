// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Models;

/// <summary>
/// 基于进程内线程安全字典实现的模型密钥存储，避免密钥落入 SQLite 或明文配置文件。
/// </summary>
public sealed class InMemoryModelSecretStore : IModelSecretStore
{
    private readonly ConcurrentDictionary<string, string> _secrets = new(StringComparer.OrdinalIgnoreCase);

    /// <inheritdoc />
    public void SetSecret(string providerId, string? secret)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(providerId);
        if (string.IsNullOrWhiteSpace(secret))
        {
            this._secrets.TryRemove(providerId, out _);
            return;
        }

        this._secrets[providerId] = secret.Trim();
    }

    /// <inheritdoc />
    public string? GetSecret(string providerId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(providerId);
        return this._secrets.TryGetValue(providerId, out string? secret) ? secret : null;
    }

    /// <inheritdoc />
    public bool HasSecret(string providerId)
    {
        return !string.IsNullOrWhiteSpace(this.GetSecret(providerId));
    }
}
