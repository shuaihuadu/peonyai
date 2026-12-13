// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>将一种模型协议适配为统一对话客户端。</summary>
public interface IChatClientProvider
{
    /// <summary>获取支持的协议。</summary>
    ModelApiFormat ApiFormat { get; }

    /// <summary>使用已解析的连接创建客户端，调用者负责释放。</summary>
    /// <param name="connection">进程内连接上下文。</param>
    /// <param name="modelId">模型或部署标识。</param>
    /// <returns>统一对话客户端。</returns>
    IChatClient CreateClient(ModelConnectionContext connection, string modelId);
}
