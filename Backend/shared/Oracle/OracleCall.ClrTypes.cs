using Oracle.ManagedDataAccess.Client;
using Oracle.ManagedDataAccess.Types;

namespace SIR.Data.Oracle;

public sealed partial class OracleCall
{

    /// <summary>
    /// Agrega un Int16 de entrada y salida.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InOutInt16(string name, short? value) =>
        InOut(name, OracleDbType.Int16, value);

    /// <summary>
    /// Agrega un Int32 de entrada y salida.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InOutInt32(string name, int? value) =>
        InOut(name, OracleDbType.Int32, value);

    /// <summary>
    /// Agrega un Int64 de entrada y salida.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InOutInt64(string name, long? value) =>
        InOut(name, OracleDbType.Int64, value);

    /// <summary>
    /// Declara un retorno Int16.
    /// </summary>
    /// <param name="name">Nombre lógico del retorno.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall ReturnInt16(string name = "return_value") =>
        Return(OracleDbType.Int16, name);

    /// <summary>
    /// Declara un retorno Int32.
    /// </summary>
    /// <param name="name">Nombre lógico del retorno.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall ReturnInt32(string name = "return_value") =>
        Return(OracleDbType.Int32, name);

    /// <summary>
    /// Declara un retorno Int64.
    /// </summary>
    /// <param name="name">Nombre lógico del retorno.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall ReturnInt64(string name = "return_value") =>
        Return(OracleDbType.Int64, name);

    /// <summary>
    /// Declara un retorno NUMBER leído como decimal.
    /// </summary>
    /// <param name="name">Nombre lógico del retorno.</param>
    /// <param name="precision">Precisión opcional.</param>
    /// <param name="scale">Escala opcional.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall ReturnDecimal(string name = "return_value", byte? precision = null, byte? scale = null) =>
        Return(OracleDbType.Decimal, name, precision: precision, scale: scale);

    /// <summary>
    /// Agrega un Byte de entrada.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InByte(string name, byte? value) =>
        In(name, OracleDbType.Byte, value);

    /// <summary>
    /// Agrega un Byte de salida.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall OutByte(string name) =>
        Out(name, OracleDbType.Byte);

    /// <summary>
    /// Agrega un Byte de entrada y salida.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InOutByte(string name, byte? value) =>
        InOut(name, OracleDbType.Byte, value);

    /// <summary>
    /// Declara un retorno Byte.
    /// </summary>
    /// <param name="name">Nombre lógico del retorno.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall ReturnByte(string name = "return_value") =>
        Return(OracleDbType.Byte, name);

    /// <summary>
    /// Agrega un float de entrada (BINARY_FLOAT).
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InSingle(string name, float? value) =>
        InBinaryFloat(name, value);

    /// <summary>
    /// Agrega un float de salida (BINARY_FLOAT).
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall OutSingle(string name) =>
        OutBinaryFloat(name);

    /// <summary>
    /// Agrega un float de entrada y salida (BINARY_FLOAT).
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InOutSingle(string name, float? value) =>
        InOut(name, OracleDbType.BinaryFloat, value);

    /// <summary>
    /// Declara un retorno float (BINARY_FLOAT).
    /// </summary>
    /// <param name="name">Nombre lógico del retorno.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall ReturnSingle(string name = "return_value") =>
        Return(OracleDbType.BinaryFloat, name);

    /// <summary>
    /// Alias de InSingle.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InFloat(string name, float? value) =>
        InSingle(name, value);

    /// <summary>
    /// Alias de OutSingle.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall OutFloat(string name) =>
        OutSingle(name);

    /// <summary>
    /// Alias de InOutSingle.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InOutFloat(string name, float? value) =>
        InOutSingle(name, value);

    /// <summary>
    /// Alias de ReturnSingle.
    /// </summary>
    /// <param name="name">Nombre lógico del retorno.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall ReturnFloat(string name = "return_value") =>
        ReturnSingle(name);

    /// <summary>
    /// Agrega un double de entrada (BINARY_DOUBLE).
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InDouble(string name, double? value) =>
        InBinaryDouble(name, value);

    /// <summary>
    /// Agrega un double de salida (BINARY_DOUBLE).
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall OutDouble(string name) =>
        OutBinaryDouble(name);

    /// <summary>
    /// Agrega un double de entrada y salida (BINARY_DOUBLE).
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InOutDouble(string name, double? value) =>
        InOut(name, OracleDbType.BinaryDouble, value);

    /// <summary>
    /// Declara un retorno double (BINARY_DOUBLE).
    /// </summary>
    /// <param name="name">Nombre lógico del retorno.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall ReturnDouble(string name = "return_value") =>
        Return(OracleDbType.BinaryDouble, name);

    /// <summary>
    /// Agrega un string de entrada (VARCHAR2).
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <param name="size">Tamaño opcional.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InString(string name, string? value, int? size = null) =>
        InVarchar2(name, value, size);

    /// <summary>
    /// Agrega un string de salida (VARCHAR2).
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="size">Tamaño máximo.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall OutString(string name, int size) =>
        OutVarchar2(name, size);

    /// <summary>
    /// Agrega un string de entrada y salida (VARCHAR2).
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <param name="size">Tamaño máximo.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InOutString(string name, string? value, int size) =>
        InOutVarchar2(name, value, size);

    /// <summary>
    /// Declara un retorno string (VARCHAR2).
    /// </summary>
    /// <param name="size">Tamaño máximo.</param>
    /// <param name="name">Nombre lógico del retorno.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall ReturnString(int size, string name = "return_value") =>
        ReturnVarchar2(size, name);

    /// <summary>
    /// Agrega un char de entrada (CHAR(1)).
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InCharacter(string name, char? value) =>
        InChar(name, value?.ToString(), 1);

    /// <summary>
    /// Agrega un char de salida (CHAR(1)).
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall OutCharacter(string name) =>
        OutChar(name, 1);

    /// <summary>
    /// Agrega un char de entrada y salida (CHAR(1)).
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InOutCharacter(string name, char? value) =>
        InOut(name, OracleDbType.Char, value?.ToString(), size: 1);

    /// <summary>
    /// Declara un retorno char (CHAR(1)).
    /// </summary>
    /// <param name="name">Nombre lógico del retorno.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall ReturnCharacter(string name = "return_value") =>
        Return(OracleDbType.Char, name, size: 1);

    /// <summary>
    /// Agrega un indicador de entrada como NUMBER(1,0); no usa BOOLEAN nativo.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InBoolean(string name, bool? value) =>
        InNumber(name, BooleanNumber(value), precision: 1, scale: 0);

    /// <summary>
    /// Agrega un indicador de salida como NUMBER(1,0).
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall OutBoolean(string name) =>
        OutNumber(name, precision: 1, scale: 0);

    /// <summary>
    /// Agrega un indicador de entrada y salida como NUMBER(1,0).
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InOutBoolean(string name, bool? value) =>
        InOutNumber(name, BooleanNumber(value), precision: 1, scale: 0);

    /// <summary>
    /// Declara un retorno indicador como NUMBER(1,0).
    /// </summary>
    /// <param name="name">Nombre lógico del retorno.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall ReturnBoolean(string name = "return_value") =>
        ReturnDecimal(name, precision: 1, scale: 0);

    /// <summary>
    /// Agrega un DateTime de entrada (DATE).
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InDateTime(string name, DateTime? value) =>
        InDate(name, value);

    /// <summary>
    /// Agrega un DateTime de salida (DATE).
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall OutDateTime(string name) =>
        OutDate(name);

    /// <summary>
    /// Agrega un DateTime de entrada y salida (DATE).
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InOutDateTime(string name, DateTime? value) =>
        InOutDate(name, value);

    /// <summary>
    /// Declara un retorno DateTime (DATE).
    /// </summary>
    /// <param name="name">Nombre lógico del retorno.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall ReturnDateTime(string name = "return_value") =>
        ReturnDate(name);

    /// <summary>
    /// Agrega un DateOnly de entrada (DATE a medianoche).
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InDateOnly(string name, DateOnly? value) =>
        InDate(name, value?.ToDateTime(TimeOnly.MinValue));

    /// <summary>
    /// Agrega un DateOnly de salida (DATE).
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall OutDateOnly(string name) =>
        OutDate(name);

    /// <summary>
    /// Agrega un DateOnly de entrada y salida (DATE a medianoche).
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InOutDateOnly(string name, DateOnly? value) =>
        InOutDate(name, value?.ToDateTime(TimeOnly.MinValue));

    /// <summary>
    /// Declara un retorno DateOnly (DATE).
    /// </summary>
    /// <param name="name">Nombre lógico del retorno.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall ReturnDateOnly(string name = "return_value") =>
        ReturnDate(name);

    /// <summary>
    /// Agrega un DateTimeOffset de entrada (TIMESTAMP WITH TIME ZONE).
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InDateTimeOffset(string name, DateTimeOffset? value) =>
        InTimeStampTZ(name, TimestampWithOffset(value));

    /// <summary>
    /// Agrega un DateTimeOffset de salida (TIMESTAMP WITH TIME ZONE).
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall OutDateTimeOffset(string name) =>
        OutTimeStampTZ(name);

    /// <summary>
    /// Agrega un DateTimeOffset de entrada y salida (TIMESTAMP WITH TIME ZONE).
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InOutDateTimeOffset(string name, DateTimeOffset? value) =>
        InOut(name, OracleDbType.TimeStampTZ, TimestampWithOffset(value));

    /// <summary>
    /// Declara un retorno DateTimeOffset (TIMESTAMP WITH TIME ZONE).
    /// </summary>
    /// <param name="name">Nombre lógico del retorno.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall ReturnDateTimeOffset(string name = "return_value") =>
        Return(OracleDbType.TimeStampTZ, name);

    /// <summary>
    /// Agrega un TimeSpan de entrada (INTERVAL DAY TO SECOND).
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InTimeSpan(string name, TimeSpan? value) =>
        In(name, OracleDbType.IntervalDS, value);

    /// <summary>
    /// Agrega un TimeSpan de salida (INTERVAL DAY TO SECOND).
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall OutTimeSpan(string name) =>
        Out(name, OracleDbType.IntervalDS);

    /// <summary>
    /// Agrega un TimeSpan de entrada y salida (INTERVAL DAY TO SECOND).
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InOutTimeSpan(string name, TimeSpan? value) =>
        InOut(name, OracleDbType.IntervalDS, value);

    /// <summary>
    /// Declara un retorno TimeSpan (INTERVAL DAY TO SECOND).
    /// </summary>
    /// <param name="name">Nombre lógico del retorno.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall ReturnTimeSpan(string name = "return_value") =>
        Return(OracleDbType.IntervalDS, name);

    /// <summary>
    /// Agrega un arreglo de bytes de entrada (RAW).
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <param name="size">Tamaño opcional.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InBytes(string name, byte[]? value, int? size = null) =>
        InRaw(name, value, size);

    /// <summary>
    /// Agrega un arreglo de bytes de salida (RAW).
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="size">Tamaño máximo.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall OutBytes(string name, int size) =>
        OutRaw(name, size);

    /// <summary>
    /// Agrega un arreglo de bytes de entrada y salida (RAW) con una copia del arreglo.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <param name="size">Tamaño máximo.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InOutBytes(string name, byte[]? value, int size) =>
        InOut(name, OracleDbType.Raw, value is null ? null : (byte[])value.Clone(), size);

    /// <summary>
    /// Declara un retorno arreglo de bytes (RAW).
    /// </summary>
    /// <param name="size">Tamaño máximo.</param>
    /// <param name="name">Nombre lógico del retorno.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall ReturnBytes(int size, string name = "return_value") =>
        Return(OracleDbType.Raw, name, size);

    /// <summary>
    /// Convierte un indicador en 1, 0 o nulo.
    /// </summary>
    /// <param name="value">Indicador.</param>
    /// <returns>Número equivalente.</returns>
    private static decimal? BooleanNumber(bool? value) => value is null ? null : value.Value ? 1m : 0m;

    /// <summary>
    /// Convierte un DateTimeOffset en el tipo del proveedor conservando el offset.
    /// </summary>
    /// <param name="value">Fecha con offset.</param>
    /// <returns>Valor TIMESTAMP WITH TIME ZONE o nulo.</returns>
    private static OracleTimeStampTZ? TimestampWithOffset(DateTimeOffset? value)
    {
        if (value is null) return null;
        var offset = value.Value.Offset;
        var absolute = offset.Duration();
        var zone = $"{(offset < TimeSpan.Zero ? "-" : "+")}{absolute.Hours:00}:{absolute.Minutes:00}";
        return new OracleTimeStampTZ(DateTime.SpecifyKind(value.Value.DateTime, DateTimeKind.Unspecified), zone);
    }
}
