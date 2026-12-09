// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Api.Middleware;

/// <summary>
/// 校验本地宿主认证令牌（支持 <c>X-PeonyAI-Token</c>，以及兼容端点 <c>/compat/anthropic</c> 的 <c>x-api-key</c> / Bearer 认证）。
/// </summary>
/// <param name="next">下一个请求管道委托。</param>
/// <param name="hostToken">宿主启动时约定的随机访问令牌。</param>
public sealed class HostTokenAuthenticationMiddleware(RequestDelegate next, string hostToken)
{
    /// <summary>
    /// 执行当前请求的令牌校验。
    /// </summary>
    /// <param name="context">当前 HTTP 上下文。</param>
    /// <returns>异步任务。</returns>
    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Request.Path.Equals("/health", StringComparison.OrdinalIgnoreCase))
        {
            await next(context).ConfigureAwait(false);
            return;
        }

        string? provided = context.Request.Headers["X-PeonyAI-Token"].FirstOrDefault();
        if (string.IsNullOrEmpty(provided)
            && context.Request.Path.StartsWithSegments("/compat/anthropic", StringComparison.OrdinalIgnoreCase))
        {
            provided = context.Request.Headers["x-api-key"].FirstOrDefault();
            if (string.IsNullOrEmpty(provided))
            {
                string? authHeader = context.Request.Headers.Authorization.FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(authHeader)
                    && authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
                {
                    provided = authHeader["Bearer ".Length..].Trim();
                }
            }
        }

        if (!string.Equals(provided, hostToken, StringComparison.Ordinal))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new { error = "Unauthorized host request." }).ConfigureAwait(false);
            return;
        }

        await next(context).ConfigureAwait(false);
    }
}
