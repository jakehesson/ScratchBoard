using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using ScratchBoard.Utilities.Abstractions;

namespace ScratchBoard.Api.Infrastructure;

internal static class ApiProblemDetailsMapper
{
    public const string BadRequestType = "https://tools.ietf.org/html/rfc9110#section-15.5.1";
    public const string NotFoundType = "https://tools.ietf.org/html/rfc9110#section-15.5.5";
    public const string ConflictType = "https://tools.ietf.org/html/rfc9110#section-15.5.10";
    public const string InternalServerErrorType = "https://tools.ietf.org/html/rfc9110#section-15.6.1";

    public static ActionResult ToActionResult(AppError error, HttpContext httpContext)
    {
        var traceId = GetTraceId(httpContext);
        var instance = httpContext.Request.Path.Value;

        return error.Kind switch
        {
            ErrorKind.Validation => CreateValidationResult(
                error.ValidationErrors ?? new Dictionary<string, string[]>(),
                httpContext,
                error.Title),
            ErrorKind.NotFound => CreateProblemResult(
                StatusCodes.Status404NotFound,
                NotFoundType,
                error.Title,
                error.Detail,
                instance,
                traceId),
            ErrorKind.Conflict => CreateProblemResult(
                StatusCodes.Status409Conflict,
                ConflictType,
                error.Title,
                error.Detail,
                instance,
                traceId),
            ErrorKind.ServiceUnavailable => CreateProblemResult(
                StatusCodes.Status503ServiceUnavailable,
                InternalServerErrorType,
                error.Title,
                error.Detail,
                instance,
                traceId),
            _ => CreateProblemResult(
                StatusCodes.Status500InternalServerError,
                InternalServerErrorType,
                error.Title,
                error.Detail,
                instance,
                traceId)
        };
    }

    public static ActionResult InvalidGuidResult(HttpContext httpContext) =>
        CreateValidationResult(
            new Dictionary<string, string[]>(StringComparer.Ordinal)
            {
                ["id"] = ["Item id must be a valid UUID."]
            },
            httpContext);

    public static ActionResult InvalidJsonBodyResult(HttpContext httpContext, string field, string message) =>
        CreateValidationResult(
            new Dictionary<string, string[]>(StringComparer.Ordinal)
            {
                [field] = [message]
            },
            httpContext);

    public static ActionResult FromModelState(ActionContext actionContext)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        foreach (var (key, entry) in actionContext.ModelState)
        {
            if (entry.ValidationState != ModelValidationState.Invalid || entry.Errors.Count == 0)
            {
                continue;
            }

            var normalizedKey = NormalizeModelStateKey(key);
            var messages = entry.Errors
                .Select(e => string.IsNullOrWhiteSpace(e.ErrorMessage) ? "Invalid value." : e.ErrorMessage)
                .Distinct(StringComparer.Ordinal)
                .ToArray();

            if (errors.TryGetValue(normalizedKey, out var existing))
            {
                errors[normalizedKey] = existing.Concat(messages).Distinct(StringComparer.Ordinal).ToArray();
            }
            else
            {
                errors[normalizedKey] = messages;
            }
        }

        return CreateValidationResult(errors, actionContext.HttpContext);
    }

    public static string GetTraceId(HttpContext httpContext) =>
        Activity.Current?.Id ?? httpContext.TraceIdentifier;

    private static ActionResult CreateValidationResult(
        IReadOnlyDictionary<string, string[]> errors,
        HttpContext httpContext,
        string? title = null)
    {
        var problem = new ValidationProblemDetails(
            errors.ToDictionary(kvp => kvp.Key, kvp => kvp.Value, StringComparer.Ordinal))
        {
            Type = BadRequestType,
            Title = title ?? "One or more validation errors occurred.",
            Status = StatusCodes.Status400BadRequest,
            Instance = httpContext.Request.Path.Value
        };
        problem.Extensions["traceId"] = GetTraceId(httpContext);

        return new ObjectResult(problem)
        {
            StatusCode = StatusCodes.Status400BadRequest,
            ContentTypes = { "application/problem+json" }
        };
    }

    private static ActionResult CreateProblemResult(
        int statusCode,
        string type,
        string title,
        string detail,
        string? instance,
        string traceId)
    {
        var problem = new ProblemDetails
        {
            Type = type,
            Title = title,
            Status = statusCode,
            Detail = detail,
            Instance = instance
        };
        problem.Extensions["traceId"] = traceId;

        return new ObjectResult(problem)
        {
            StatusCode = statusCode,
            ContentTypes = { "application/problem+json" }
        };
    }

    private static string NormalizeModelStateKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key) || key == "$")
        {
            return "request";
        }

        if (key.StartsWith("$.", StringComparison.Ordinal))
        {
            return key[2..];
        }

        return key;
    }
}
