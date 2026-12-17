namespace ScratchBoard.Utilities.Abstractions;

public enum ErrorKind
{
    Validation,
    NotFound,
    Conflict,
    Unexpected,
    ServiceUnavailable
}

public sealed record AppError(
    ErrorKind Kind,
    string Title,
    string Detail,
    IReadOnlyDictionary<string, string[]>? ValidationErrors = null)
{
    public static AppError Validation(
        IReadOnlyDictionary<string, string[]> errors,
        string? detail = null) =>
        new(
            ErrorKind.Validation,
            "One or more validation errors occurred.",
            detail ?? "One or more validation errors occurred.",
            errors);

    public static AppError Validation(string field, string message) =>
        Validation(new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            [field] = [message]
        });

    public static AppError NotFound(Guid id) =>
        new(
            ErrorKind.NotFound,
            "Item not found",
            $"Scratch item '{id}' was not found.");

    public static AppError Conflict(string? detail = null) =>
        new(
            ErrorKind.Conflict,
            "Concurrency conflict",
            detail ?? "The item was modified by another request. Reload the latest version and try again.");

    public static AppError Unexpected(string? detail = null) =>
        new(
            ErrorKind.Unexpected,
            "An unexpected error occurred.",
            detail ?? "An unexpected error occurred while processing the request.");

    public static AppError ServiceUnavailable(string? detail = null) =>
        new(
            ErrorKind.ServiceUnavailable,
            "Service unavailable",
            detail ?? "The backing database is currently unavailable.");
}

public readonly struct Result
{
    private Result(bool isSuccess, AppError? error)
    {
        IsSuccess = isSuccess;
        Error = error;
    }

    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public AppError? Error { get; }

    public static Result Success() => new(true, null);

    public static Result Failure(AppError error) =>
        new(false, error ?? throw new ArgumentNullException(nameof(error)));
}

public readonly struct Result<T>
{
    private readonly T? _value;

    private Result(bool isSuccess, T? value, AppError? error)
    {
        IsSuccess = isSuccess;
        _value = value;
        Error = error;
    }

    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public AppError? Error { get; }

    public T Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException("Cannot access Value on a failed Result.");

    public static Result<T> Success(T value) => new(true, value, null);

    public static Result<T> Failure(AppError error) =>
        new(false, default, error ?? throw new ArgumentNullException(nameof(error)));
}
