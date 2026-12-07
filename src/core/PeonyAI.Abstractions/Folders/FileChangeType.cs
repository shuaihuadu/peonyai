// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Folders;

/// <summary>
/// 表示文件夹中的文件变更类型。
/// </summary>
public enum FileChangeType
{
    /// <summary>
    /// 新增文件。
    /// </summary>
    Added = 0,

    /// <summary>
    /// 修改已有文件。
    /// </summary>
    Modified = 1,

    /// <summary>
    /// 删除已有文件。
    /// </summary>
    Deleted = 2,
}
