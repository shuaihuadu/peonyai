// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Agents;

/// <summary>
/// 描述外部智能体运行时的安装源与版本检测元数据，支持各适配器插件自注册。
/// </summary>
/// <param name="AgentId">获取智能体唯一标识（如 codex / claude-code / antigravity）。</param>
/// <param name="InstallKind">获取安装方式分类（如 npm / script / builtin / manual）。</param>
/// <param name="PackageName">获取包管理器包名（如 <c>@openai/codex@latest</c>）。</param>
/// <param name="ExecutableName">获取本机 CLI 可执行文件名（如 <c>codex</c> / <c>claude</c> / <c>agy</c>）。</param>
/// <param name="ManualGuidance">获取不支持自动安装时的提示文案。</param>
public sealed record AgentRuntimePackageDescriptor(
    string AgentId,
    string InstallKind,
    string? PackageName = null,
    string? ExecutableName = null,
    string? ManualGuidance = null);
