// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 表示投递给知识库解析 Worker 的消息负载。
/// </summary>
/// <param name="DocumentId">待解析文档标识。</param>
public sealed record class KnowledgeBaseDocumentParseRequest(Guid DocumentId)
{
    /// <summary>
    /// 获取知识库解析队列名称。
    /// </summary>
    public const string QueueName = "kb-ingest";
}
