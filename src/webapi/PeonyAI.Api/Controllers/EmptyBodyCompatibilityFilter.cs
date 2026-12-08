// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Controllers;

/// <summary>保留必要请求体缺失时的空 400，不改变有请求体时的媒体类型校验。</summary>
public sealed class EmptyBodyCompatibilityFilter : IActionFilter, IOrderedFilter
{
    /// <summary>在 MVC 媒体类型错误过滤器之前处理空请求体。</summary>
    public int Order => -3100;

    /// <inheritdoc />
    public void OnActionExecuting(ActionExecutingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.HttpContext.Features.Get<IHttpRequestBodyDetectionFeature>()?.CanHaveBody == false
            && context.ModelState.Values.Any(static entry => entry.Errors.Any(static error => error.Exception is UnsupportedContentTypeException)))
        {
            context.Result = new BadRequestResult();
        }
    }

    /// <inheritdoc />
    public void OnActionExecuted(ActionExecutedContext context)
    {
    }
}
