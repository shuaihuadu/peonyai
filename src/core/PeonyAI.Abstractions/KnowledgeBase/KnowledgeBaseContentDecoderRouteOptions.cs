// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 配置单个 MIME 内容类型使用的 Decoder Provider。
/// </summary>
public sealed class KnowledgeBaseContentDecoderRouteOptions
{
    /// <summary>
    /// 获取或设置文档 MIME 内容类型。
    /// </summary>
    public required string ContentType { get; set; }

    /// <summary>
    /// 获取或设置 Decoder Provider 的稳定名称。
    /// </summary>
    public required string Provider { get; set; }
}
