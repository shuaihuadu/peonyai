// Copyright (c) ShuaiHua Du. All rights reserved.

using Microsoft.Extensions.DependencyInjection;

namespace PeonyAI.Queue.Channels;

/// <summary><see cref="IPeonyAIBuilder"/> 的进程内默认 Queue Provider 唯一入口扩展（dev / unit test）。</summary>
public static class ChannelsQueueBuilderExtensions
{
    /// <summary>注册进程内默认的 <see cref="IQueueProvider"/> 实现。</summary>
    /// <param name="builder">PeonyAI Builder DSL 入口。</param>
    /// <returns>供链式调用的 <paramref name="builder"/>。</returns>
    public static IPeonyAIBuilder UseChannelsQueue(this IPeonyAIBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.AddSingleton<IQueueProvider, ChannelsQueueProvider>();

        return builder;
    }
}
