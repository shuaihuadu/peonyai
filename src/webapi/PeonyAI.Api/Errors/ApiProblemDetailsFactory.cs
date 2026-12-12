// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Api.Errors;

internal static class ApiProblemDetailsFactory
{
    private const string ProblemContentType = "application/problem+json";
    private static readonly ResourceManager resources = new("PeonyAI.Api.Resources.ErrorMessages", typeof(ApiProblemDetailsFactory).Assembly);

    internal static ProblemDetails Create(HttpContext context, ErrorDescriptor error)
    {
        CultureInfo culture = CultureInfo.CurrentUICulture;
        CultureInfo resourceCulture = culture.Name == "zh-CN" ? CultureInfo.InvariantCulture : culture;
        ResourceSet? localized = resources.GetResourceSet(resourceCulture, createIfNotExists: true, tryParents: false);
        string fallbackKey = error.Kind switch
        {
            ErrorKind.InvalidRequest => "fallback.invalid_request",
            ErrorKind.NotFound => "fallback.not_found",
            _ => PeonyErrors.InternalError.Code,
        };
        (string Title, string Detail)? message = ReadMessage(localized, error.Code) ?? ReadMessage(localized, fallbackKey);
        if (message is null)
        {
            ResourceSet? neutral = resources.GetResourceSet(CultureInfo.InvariantCulture, createIfNotExists: true, tryParents: false);
            message = ReadMessage(neutral, fallbackKey);
            culture = CultureInfo.GetCultureInfo("zh-CN");
        }

        context.Response.Headers.ContentLanguage = culture.Name;
        context.Response.Headers.AppendCommaSeparatedValues("Vary", "Accept-Language");
        ProblemDetails problem = new()
        {
            Type = $"urn:peonyai:error:{error.Code}",
            Status = error.Kind switch
            {
                ErrorKind.InvalidRequest => StatusCodes.Status400BadRequest,
                ErrorKind.NotFound => StatusCodes.Status404NotFound,
                _ => StatusCodes.Status500InternalServerError,
            },
            Title = message?.Title,
            Detail = message?.Detail,
        };
        problem.Extensions["code"] = error.Code;
        problem.Extensions["requestId"] = context.TraceIdentifier;
        if (Activity.Current is { } activity)
        {
            problem.Extensions["traceId"] = activity.TraceId.ToString();
        }

        return problem;
    }

    private static (string Title, string Detail)? ReadMessage(ResourceSet? resourceSet, string key)
    {
        string? title = resourceSet?.GetString($"{key}.title");
        string? detail = resourceSet?.GetString($"{key}.detail");
        return string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(detail) ? null : (title, detail);
    }

    internal static ObjectResult ErrorResponse(this ControllerBase controller, ErrorDescriptor error)
    {
        ProblemDetails problem = Create(controller.HttpContext, error);
        return new ObjectResult(problem)
        {
            StatusCode = problem.Status,
            ContentTypes = { ProblemContentType },
        };
    }

    internal static Task WriteInternalErrorAsync(HttpContext context)
    {
        ProblemDetails problem = Create(context, PeonyErrors.InternalError);
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        return context.Response.WriteAsJsonAsync(problem, options: null, contentType: ProblemContentType, cancellationToken: context.RequestAborted);
    }
}
