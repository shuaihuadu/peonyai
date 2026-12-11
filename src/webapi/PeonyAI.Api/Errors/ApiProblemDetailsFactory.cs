// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Api.Errors;

internal static class ApiProblemDetailsFactory
{
    private const string ProblemContentType = "application/problem+json";
    private static readonly ResourceManager resources = new("PeonyAI.Api.Resources.ErrorMessages", typeof(ApiProblemDetailsFactory).Assembly);

    internal static ProblemDetails Create(HttpContext context, ErrorDescriptor error)
    {
        context.Response.Headers.ContentLanguage = CultureInfo.CurrentUICulture.Name;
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
            Title = resources.GetString($"{error.Code}.title"),
            Detail = resources.GetString($"{error.Code}.detail"),
        };
        problem.Extensions["code"] = error.Code;
        problem.Extensions["requestId"] = context.TraceIdentifier;
        if (Activity.Current is { } activity)
        {
            problem.Extensions["traceId"] = activity.TraceId.ToString();
        }

        return problem;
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
