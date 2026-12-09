// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Models;

/// <summary>
/// 表示单一模型提供方类型的 <see cref="IChatClient"/> 构建策略接口。
/// </summary>
public interface IChatClientProvider
{
    /// <summary>
    /// 获取当前策略支持的模型提供方类型。
    /// </summary>
    ModelProviderType ProviderType { get; }

    /// <summary>
    /// 按配置与密钥创建统一的对话客户端。
    /// </summary>
    /// <param name="config">模型提供方配置。</param>
    /// <param name="secret">解析后的密钥（可为空）。</param>
    /// <param name="modelId">目标模型或部署名称。</param>
    /// <param name="useResponses">是否优先使用 Responses API。</param>
    /// <returns>对话客户端实例。</returns>
    IChatClient CreateClient(ModelProviderConfig config, string? secret, string modelId, bool useResponses);

    /// <summary>
    /// 清除指定提供方的内部缓存（若策略实现了客户端缓存）。
    /// </summary>
    /// <param name="providerId">提供方标识。</param>
    void Invalidate(string providerId)
    {
    }

    /// <summary>
    /// 将连通性测试异常映射为面向用户的稳定错误描述。
    /// </summary>
    /// <param name="config">模型提供方配置。</param>
    /// <param name="exception">捕获到的异常。</param>
    /// <returns>友好错误消息。</returns>
    string MapConnectionError(ModelProviderConfig config, Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return exception.Message;
    }
}
