namespace HamyarGhasst.Application.Common;

public sealed record AppError(string Code, string Message, int StatusCode = 400);

public sealed class AppResult<T>
{
    public bool IsSuccess { get; }
    public T? Value { get; }
    public AppError? Error { get; }

    private AppResult(bool isSuccess, T? value, AppError? error)
    {
        IsSuccess = isSuccess;
        Value = value;
        Error = error;
    }

    public static AppResult<T> Success(T value) => new(true, value, null);
    public static AppResult<T> Failure(string code, string message, int statusCode = 400)
        => new(false, default, new AppError(code, message, statusCode));
}

public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount);
