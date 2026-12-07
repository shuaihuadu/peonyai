// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Agents;

/// <summary>
/// 表示本轮任务执行失败的事件。
/// </summary>
/// <param name="ErrorCode">获取错误码。</param>
/// <param name="Message">获取面向调用方的错误说明。</param>
public sealed record RunFailedEvent(string ErrorCode, string Message) : AgentRunEvent;
