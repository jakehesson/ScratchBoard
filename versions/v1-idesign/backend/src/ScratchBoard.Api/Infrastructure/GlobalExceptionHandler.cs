using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace ScratchBoard.Api.Infrastructure;

internal sealed class GlobalExceptionHandler(
    ILogger<GlobalExceptionHandler> logger,
    IHostEnvironment environment) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var traceId = ApiProblemDetailsMapper.GetTraceId(httpContext);
        logger.LogError(
            exception,
            "Unhandled exception while processing {Method} {Path}. TraceId={TraceId}",
            httpContext.Request.Method,
            httpContext.Request.Path.Value,
            traceId);

        var detail = environment.IsDevelopment()
            ? exception.Message
            : $"An unexpected error occurred. Reference traceId '{traceId}' for diagnostics.";

        var problem = new ProblemDetails
        {
            Type = ApiProblemDetailsMapper.InternalServerErrorType,
            Title = "An unexpected error occurred.",
            Status = StatusCodes.Status500InternalServerError,
            Detail = detail,
            Instance = httpContext.Request.Path.Value
        };
        problem.Extensions["traceId"] = traceId;

        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        httpContext.Response.ContentType = "application/problem+json";
        await httpContext.Response.WriteAsJsonAsync(
            problem,
            options: null,
            contentType: "application/problem+json",
            cancellationToken: cancellationToken).ConfigureAwait(false);

        return true;
    }
}
