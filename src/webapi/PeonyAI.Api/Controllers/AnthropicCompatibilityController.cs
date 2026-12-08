// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Controllers;

/// <summary>Anthropic 协议兼容接口，保留原桥接响应与事件流。</summary>
/// <param name="bridge">协议桥接服务。</param>
[ApiController]
[Route("compat/anthropic/{providerId}/v1/messages")]
public sealed class AnthropicCompatibilityController(AnthropicMessagesBridge bridge) : ControllerBase
{
    /// <summary>处理兼容消息请求。</summary>
    /// <param name="providerId">模型提供方标识。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>桥接响应完成任务。</returns>
    [HttpPost]
    public Task MessagesAsync(string providerId, CancellationToken ct) => bridge.HandleMessagesAsync(providerId, this.HttpContext, ct);

    /// <summary>估算兼容消息的 token 数量。</summary>
    /// <param name="ct">取消令牌。</param>
    /// <returns>响应完成任务。</returns>
    [HttpPost("count_tokens")]
    public Task CountTokensAsync(CancellationToken ct) => AnthropicMessagesBridge.HandleCountTokensAsync(this.HttpContext, ct);
}
