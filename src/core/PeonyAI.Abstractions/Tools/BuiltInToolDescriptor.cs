// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Tools;

/// <summary>
/// 描述系统内置工具的元数据与开关状态。
/// </summary>
/// <param name="Id">获取工具唯一标识。</param>
/// <param name="Name">获取展示名称。</param>
/// <param name="Description">获取功能说明。</param>
/// <param name="Enabled">获取当前是否已开启。</param>
public sealed record BuiltInToolDescriptor(
    string Id,
    string Name,
    string Description,
    bool Enabled);
