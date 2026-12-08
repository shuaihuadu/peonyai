// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.AgentClientProtocol;

/// <summary>
/// 表示 ACP 权限请求中的单个可选项。
/// </summary>
/// <param name="OptionId">权限选项唯一标识。</param>
/// <param name="Name">展示给用户的选项名称。</param>
/// <param name="Behavior">选项语义类型（<c>allow_once</c>、<c>allow_always</c>、<c>reject_once</c>、<c>reject_always</c>）。</param>
public sealed record AcpPermissionOption(string OptionId, string Name, string Behavior);
