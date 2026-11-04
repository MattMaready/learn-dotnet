namespace Contoso.SharedKernel;

/// <summary>An expected failure: a machine-readable code and a human-readable message.</summary>
/// <param name="Code">A stable code such as <c>order.not_found</c>.</param>
/// <param name="Message">A message suitable for showing to a user or API client.</param>
public readonly record struct Error(string Code, string Message);

/// <summary>"No value": the result type for operations that succeed without returning anything.</summary>
public readonly record struct Unit
{
    /// <summary>The single value of <see cref="Unit"/>.</summary>
    public static readonly Unit Value;
}

/// <summary>Either a value or an <see cref="Error"/>.</summary>
/// <typeparam name="T">The success value type.</typeparam>
public readonly struct Result<T>
{
    private readonly T? _value;

    private Result(T? value, Error? error) => (_value, Error) = (value, error);

    /// <summary>The error, or null on success.</summary>
    public Error? Error { get; }

    /// <summary>True when there is no error.</summary>
    public bool IsSuccess => Error is null;

    /// <summary>The value. Throws if the result is a failure.</summary>
    public T Value => IsSuccess ? _value! : throw new InvalidOperationException($"No value: {Error!.Value.Code}");

    /// <summary>Creates a successful result.</summary>
    public static Result<T> Success(T value) => new(value, null);

    /// <summary>Creates a failed result.</summary>
    public static Result<T> Failure(Error error) => new(default, error);

    /// <summary>Lets you return a value directly from a method that returns a result.</summary>
    public static implicit operator Result<T>(T value) => Success(value);

    /// <summary>Lets you return an error directly from a method that returns a result.</summary>
    public static implicit operator Result<T>(Error error) => Failure(error);

    /// <summary>Runs one of two functions depending on success or failure.</summary>
    public TOut Match<TOut>(Func<T, TOut> onSuccess, Func<Error, TOut> onFailure) =>
        IsSuccess ? onSuccess(_value!) : onFailure(Error!.Value);

    /// <summary>Transforms the value if successful.</summary>
    public Result<TOut> Map<TOut>(Func<T, TOut> map) => IsSuccess ? map(_value!) : Error!.Value;

    /// <summary>Chains another operation that can fail.</summary>
    public Result<TOut> Bind<TOut>(Func<T, Result<TOut>> next) => IsSuccess ? next(_value!) : Error!.Value;
}
