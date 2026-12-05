// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Text.Json.Serialization;

namespace PeonyAI;

/// <summary>
/// 表示知识库文档的解析状态。
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum KnowledgeBaseDocumentParseStatus
{
    /// <summary>
    /// 文档已上传，正在等待 Worker 处理。
    /// </summary>
    Pending,

    /// <summary>
    /// Worker 正在解析文档。
    /// </summary>
    Processing,

    /// <summary>
    /// 文档已成功解析。
    /// </summary>
    Succeeded,

    /// <summary>
    /// 文档解析失败。
    /// </summary>
    Failed,
}
