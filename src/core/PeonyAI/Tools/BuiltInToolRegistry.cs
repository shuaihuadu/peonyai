// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Collections.Concurrent;
using PeonyAI.Abstractions.Tools;

namespace PeonyAI.Tools;

/// <summary>
/// 管理系统内置工具的注册与开关状态，供后续迭代逐步扩展具体内置工具。
/// </summary>
/// <param name="providers">已注册的系统内置工具提供器集合。</param>
public sealed class BuiltInToolRegistry(IEnumerable<IBuiltInToolProvider> providers)
{
    private readonly ConcurrentDictionary<string, BuiltInToolDescriptor> _tools = new(
        providers.Select(static p => new KeyValuePair<string, BuiltInToolDescriptor>(p.Descriptor.Id, p.Descriptor)),
        StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// 列出所有已注册的系统内置工具。
    /// </summary>
    /// <returns>按名称排序的内置工具描述集合。</returns>
    public IReadOnlyList<BuiltInToolDescriptor> ListTools()
    {
        return this._tools.Values
            .OrderBy(static tool => tool.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// 更新指定系统内置工具的启用状态。
    /// </summary>
    /// <param name="toolId">工具唯一标识。</param>
    /// <param name="enabled">目标启用状态。</param>
    /// <returns>更新后的工具描述；未找到时返回 <see langword="null"/>。</returns>
    public BuiltInToolDescriptor? SetEnabled(string toolId, bool enabled)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(toolId);
        if (!this._tools.TryGetValue(toolId, out BuiltInToolDescriptor? existing))
        {
            return null;
        }

        BuiltInToolDescriptor updated = existing with { Enabled = enabled };
        this._tools[toolId] = updated;
        return updated;
    }
}
