// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Folders;

/// <summary>
/// 表示任务生成成果的展示类型。
/// </summary>
public enum ArtifactKind
{
    /// <summary>
    /// Markdown 文档。
    /// </summary>
    Markdown = 0,

    /// <summary>
    /// 表格数据（CSV / XLSX）。
    /// </summary>
    Table = 1,

    /// <summary>
    /// 通用本地文件。
    /// </summary>
    File = 2,
}
