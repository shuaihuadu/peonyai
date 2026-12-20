// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>描述已经校验的成果文件及其可选预览。</summary>
/// <param name="Path">获取供桌面应用打开的绝对路径。</param>
/// <param name="Text">获取文本或 Markdown 预览。</param>
/// <param name="Rows">获取 CSV 预览行。</param>
public sealed record TaskArtifactContent(string Path, string? Text = null, IReadOnlyList<string[]>? Rows = null);
