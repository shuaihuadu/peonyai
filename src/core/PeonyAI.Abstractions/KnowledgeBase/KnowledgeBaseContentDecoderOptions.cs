// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 配置知识库内容类型到 Decoder Provider 的显式路由。
/// </summary>
public sealed class KnowledgeBaseContentDecoderOptions
{
    /// <summary>
    /// 获取或设置 MIME 内容类型到 Decoder Provider 名称的路由列表。
    /// </summary>
    public List<KnowledgeBaseContentDecoderRouteOptions> Routes { get; set; } = [];
}
