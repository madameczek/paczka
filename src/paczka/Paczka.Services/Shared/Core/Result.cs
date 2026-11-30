namespace Paczka.Services.Shared.Core;

/// <summary>A business error: <see cref="Code"/> is a business error code (e.g. <c>POINT_NOT_FOUND</c>, D20).</summary>
public sealed record Error(string Code, string Message);

/// <summary>Outcome of a handler (D22): a value or a business error. Infrastructure failures throw.</summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1000", Justification = "Result<T>.Success / Failure is the usual factory pattern of result types.")]
public sealed class Result<T>
{
    private readonly T? _value;

    private Result(T? value, Error? error)
    {
        _value = value;
        Error = error;
    }

    public Error? Error { get; }

    public bool IsSuccess => Error is null;

    public T Value => IsSuccess ? _value! : throw new InvalidOperationException($"Result failed with {Error!.Code}; there is no value.");

    public static Result<T> Success(T value) => new(value, null);

    public static Result<T> Failure(string code, string message) => new(default, new Error(code, message));

    public static Result<T> Failure(Error error) => new(default, error);
}

/// <summary>Marker for handlers – used only to register them by scanning (src/paczka/CLAUDE.md).</summary>
public interface IHandler;
