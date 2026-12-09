// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 表示外部智能体运行时的版本更新检查结果。
/// </summary>
/// <param name="AgentId">智能体标识。</param>
/// <param name="CurrentVersion">本机解析出的语义版本号。</param>
/// <param name="LatestVersion">npm 官方源上的最新语义版本号。</param>
/// <param name="HasUpdate">是否存在可更新的新版本。</param>
public sealed record AgentUpdateCheckResult(
    string AgentId,
    string? CurrentVersion,
    string? LatestVersion,
    bool HasUpdate);
