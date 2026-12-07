// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Folders;

/// <summary>
/// 描述任务生成的可预览成果元数据。
/// </summary>
/// <param name="Id">获取成果唯一标识。</param>
/// <param name="Label">获取展示名称。</param>
/// <param name="RelativePath">获取相对于目标文件夹的路径。</param>
/// <param name="Kind">获取成果类型。</param>
public sealed record ArtifactInfo(
    string Id,
    string Label,
    string RelativePath,
    ArtifactKind Kind);
