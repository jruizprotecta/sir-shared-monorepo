using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace SIR.Data.Oracle;

internal static class ClrValue
{

    /// <summary>
    /// Convierte el valor al tipo solicitado sin pérdida silenciosa: enteros sin decimales, indicadores 0/1
    /// y nulos solo hacia tipos que los admiten.
    /// </summary>
    /// <typeparam name="T">Tipo .NET de destino.</typeparam>
    /// <param name="input">Valor normalizado o del proveedor.</param>
    /// <param name="name">Nombre de la salida o columna, para el mensaje de error.</param>
    /// <returns>Valor convertido.</returns>
    [return: MaybeNull]
    public static T Read<T>(object? input, string name)
    {
        var target = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
        var supported = target == typeof(byte) || target == typeof(short) || target == typeof(int) || target == typeof(long)
            || target == typeof(decimal) || target == typeof(float) || target == typeof(double) || target == typeof(bool)
            || target == typeof(string) || target == typeof(char) || target == typeof(DateTime) || target == typeof(DateOnly)
            || target == typeof(DateTimeOffset) || target == typeof(TimeSpan) || target == typeof(byte[]);
        if (!supported) throw new NotSupportedException($"El tipo C# {typeof(T).Name} no está soportado por Get<T>.");

        var value = OracleExecutor.Normalize(input);
        if (value is null)
        {
            if (typeof(T).IsValueType && Nullable.GetUnderlyingType(typeof(T)) is null)
                throw new InvalidDataException($"La salida {name} es NULL; solicite un tipo nullable.");
            return default;
        }

        object converted;
        if (target == typeof(byte[]) && value is byte[] bytes) converted = (byte[])bytes.Clone();
        else if (target.IsInstanceOfType(value)) converted = value;
        else if (target == typeof(char) && value is string { Length: 1 } text) converted = text[0];
        else if (target == typeof(DateOnly) && value is DateTime date) converted = DateOnly.FromDateTime(date);
        else if (IsNumber(value)) converted = ConvertNumber(value, target, name);
        else throw Incompatible(name, target);
        return (T)converted;
    }

    /// <summary>
    /// Convierte un número al tipo numérico o indicador de destino.
    /// </summary>
    /// <param name="value">Número normalizado.</param>
    /// <param name="target">Tipo de destino sin Nullable.</param>
    /// <param name="name">Nombre de la salida o columna.</param>
    /// <returns>Valor convertido.</returns>
    private static object ConvertNumber(object value, Type target, string name)
    {
        if (target == typeof(bool))
        {
            return Convert.ToDecimal(value, CultureInfo.InvariantCulture) switch
            {
                0 => false,
                1 => true,
                _ => throw new InvalidDataException($"La salida {name} no es un indicador 0/1."),
            };
        }
        if (target == typeof(byte) || target == typeof(short) || target == typeof(int) || target == typeof(long))
        {
            var number = Convert.ToDecimal(value, CultureInfo.InvariantCulture);
            if (decimal.Truncate(number) != number)
                throw new InvalidDataException($"La salida {name} tiene decimales; no se puede leer como entero.");
            return target == typeof(byte) ? checked((byte)number)
                : target == typeof(short) ? checked((short)number)
                : target == typeof(int) ? checked((int)number)
                : (object)checked((long)number);
        }
        if (target == typeof(decimal)) return Convert.ToDecimal(value, CultureInfo.InvariantCulture);
        if (target == typeof(float)) return Convert.ToSingle(value, CultureInfo.InvariantCulture);
        if (target == typeof(double)) return Convert.ToDouble(value, CultureInfo.InvariantCulture);
        throw Incompatible(name, target);
    }

    /// <summary>
    /// Indica si el valor es numérico.
    /// </summary>
    /// <param name="value">Valor normalizado.</param>
    /// <returns>Verdadero para tipos numéricos.</returns>
    private static bool IsNumber(object value) => value is byte or short or int or long or decimal or float or double;

    /// <summary>
    /// Crea el error de tipo incompatible.
    /// </summary>
    /// <param name="name">Nombre de la salida o columna.</param>
    /// <param name="target">Tipo de destino.</param>
    /// <returns>Excepción de datos inválidos.</returns>
    private static InvalidDataException Incompatible(string name, Type target) =>
        new($"La salida {name} no es compatible con {target.Name}.");
}
