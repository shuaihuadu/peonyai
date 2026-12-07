// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Folders;

/// <summary>
/// 记录一次任务对目标文件夹内单个文件的变更与恢复状态。
/// </summary>
/// <param name="Id">获取变更记录标识。</param>
/// <param name="TaskId">获取所属任务标识。</param>
/// <param name="RelativePath">获取相对路径。</param>
/// <param name="ChangeType">获取变更类型。</param>
/// <param name="BackupBlobPath">获取备份文件存储路径。</param>
/// <param name="DiffPreview">获取轻量文本差异摘要。</param>
/// <param name="Restored">获取是否已执行恢复原样。</param>
/// <param name="CreatedAt">获取记录创建时间。</param>
public sealed record FileChangeRecord(
    Guid Id,
    Guid TaskId,
    string RelativePath,
    FileChangeType ChangeType,
    string? BackupBlobPath,
    string? DiffPreview,
    bool Restored,
    DateTimeOffset CreatedAt);
