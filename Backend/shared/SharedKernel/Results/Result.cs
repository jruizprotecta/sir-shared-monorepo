namespace SIR.SharedKernel.Results;

public class Result
{
    private readonly Error? error;

    /// <summary>
    /// Construye un resultado validando la coherencia entre éxito y error.
    /// </summary>
    /// <param name="isSuccess">Indica si la operación fue exitosa.</param>
    /// <param name="error">Error controlado; nulo cuando la operación es exitosa.</param>
    protected Result(bool isSuccess, Error? error)
    {
        if (isSuccess && error is not null)
            throw new ArgumentException("Un resultado exitoso no lleva error.", nameof(error));
        if (!isSuccess && error is null)
            throw new ArgumentNullException(nameof(error), "Un resultado fallido requiere error.");
        IsSuccess = isSuccess;
        this.error = error;
    }

    public bool IsSuccess { get; }

    public bool IsFailure => !IsSuccess;

    public Error Error => error ?? throw new InvalidOperationException("El resultado es exitoso: no tiene error.");

    /// <summary>
    /// Crea un resultado exitoso sin valor.
    /// </summary>
    /// <returns>Resultado exitoso.</returns>
    public static Result Success() => new(true, null);

    /// <summary>
    /// Crea un resultado fallido sin valor.
    /// </summary>
    /// <param name="error">Error que explica el rechazo.</param>
    /// <returns>Resultado fallido.</returns>
    public static Result Failure(Error error) => new(false, error);

    /// <summary>
    /// Crea un resultado exitoso con valor.
    /// </summary>
    /// <typeparam name="T">Tipo del valor de salida.</typeparam>
    /// <param name="value">Valor producido por la operación.</param>
    /// <returns>Resultado exitoso con el valor indicado.</returns>
    public static Result<T> Success<T>(T value) => new(value, true, null);

    /// <summary>
    /// Crea un resultado fallido del tipo esperado.
    /// </summary>
    /// <typeparam name="T">Tipo del valor que se esperaba.</typeparam>
    /// <param name="error">Error que explica el rechazo.</param>
    /// <returns>Resultado fallido sin valor.</returns>
    public static Result<T> Failure<T>(Error error) => new(default, false, error);

    /// <summary>
    /// Convierte un error en un resultado fallido sin valor.
    /// </summary>
    /// <param name="error">Error controlado.</param>
    public static implicit operator Result(Error error) => Failure(error);
}

public sealed class Result<T> : Result
{
    private readonly T? value;

    /// <summary>
    /// Construye un resultado con valor o con error controlado.
    /// </summary>
    /// <param name="value">Valor disponible cuando la operación es exitosa.</param>
    /// <param name="isSuccess">Indica si la operación fue exitosa.</param>
    /// <param name="error">Error controlado o nulo.</param>
    internal Result(T? value, bool isSuccess, Error? error) : base(isSuccess, error) => this.value = value;

    public T Value => IsSuccess ? value! : throw new InvalidOperationException("El resultado es fallido: no tiene valor.");

    /// <summary>
    /// Convierte un error en un resultado fallido del tipo esperado.
    /// </summary>
    /// <param name="error">Error controlado.</param>
    public static implicit operator Result<T>(Error error) => Failure<T>(error);

    /// <summary>
    /// Transforma el valor cuando el resultado es exitoso y conserva el error en caso contrario.
    /// </summary>
    /// <typeparam name="TOut">Tipo del nuevo valor.</typeparam>
    /// <param name="map">Función de transformación.</param>
    /// <returns>Resultado con el valor transformado o el mismo error.</returns>
    public Result<TOut> Map<TOut>(Func<T, TOut> map) => IsSuccess ? Success(map(Value)) : Failure<TOut>(Error);
}
