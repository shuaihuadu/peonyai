// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Folders;

/// <summary>
/// 表示用户绑定的本机文件夹信息。
/// </summary>
/// <param name="Id">获取文件夹唯一标识。</param>
/// <param name="Name">获取文件夹展示名称。</param>
/// <param name="Path">获取规范化后的绝对路径。</param>
/// <param name="CreatedAt">获取创建时间。</param>
/// <param name="UpdatedAt">获取最后更新时间。</param>
public sealed record FolderInfo(
    Guid Id,
    string Name,
    string Path,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
