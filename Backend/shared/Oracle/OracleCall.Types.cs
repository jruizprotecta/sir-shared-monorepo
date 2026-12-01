using System.Data;
using Oracle.ManagedDataAccess.Client;
using Oracle.ManagedDataAccess.Types;

namespace SIR.Data.Oracle;

public sealed partial class OracleCall
{

    /// <summary>
    /// Agrega un parámetro de entrada de cualquier tipo admitido por ODP.NET.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="type">Tipo Oracle.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <param name="size">Tamaño opcional.</param>
    /// <param name="precision">Precisión opcional.</param>
    /// <param name="scale">Escala opcional.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall In(string name, OracleDbType type, object? value, int? size = null, byte? precision = null, byte? scale = null) =>
        Parameter(new(name, type, ParameterDirection.Input, value, size, precision, scale));

    /// <summary>
    /// Agrega un parámetro de salida de cualquier tipo admitido por ODP.NET.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="type">Tipo Oracle.</param>
    /// <param name="size">Tamaño opcional.</param>
    /// <param name="precision">Precisión opcional.</param>
    /// <param name="scale">Escala opcional.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall Out(string name, OracleDbType type, int? size = null, byte? precision = null, byte? scale = null) =>
        Parameter(new(name, type, ParameterDirection.Output, Size: size, Precision: precision, Scale: scale));

    /// <summary>
    /// Agrega un parámetro de entrada y salida de cualquier tipo admitido por ODP.NET.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="type">Tipo Oracle.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <param name="size">Tamaño opcional.</param>
    /// <param name="precision">Precisión opcional.</param>
    /// <param name="scale">Escala opcional.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InOut(string name, OracleDbType type, object? value, int? size = null, byte? precision = null, byte? scale = null) =>
        Parameter(new(name, type, ParameterDirection.InputOutput, value, size, precision, scale));

    /// <summary>
    /// Declara el retorno de una función con cualquier tipo admitido por ODP.NET.
    /// </summary>
    /// <param name="type">Tipo Oracle.</param>
    /// <param name="name">Nombre lógico del retorno.</param>
    /// <param name="size">Tamaño opcional.</param>
    /// <param name="precision">Precisión opcional.</param>
    /// <param name="scale">Escala opcional.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall Return(
        OracleDbType type, string name = "return_value", int? size = null, byte? precision = null, byte? scale = null) =>
        Parameter(new(name, type, ParameterDirection.ReturnValue, Size: size, Precision: precision, Scale: scale));

    /// <summary>
    /// Agrega un NUMBER de entrada desde decimal.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <param name="precision">Precisión opcional.</param>
    /// <param name="scale">Escala opcional.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InDecimal(string name, decimal? value, byte? precision = null, byte? scale = null) =>
        InNumber(name, value, precision, scale);

    /// <summary>
    /// Agrega un NUMBER de salida leído como decimal.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="precision">Precisión opcional.</param>
    /// <param name="scale">Escala opcional.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall OutDecimal(string name, byte? precision = null, byte? scale = null) =>
        OutNumber(name, precision, scale);

    /// <summary>
    /// Agrega un NUMBER de entrada y salida desde decimal.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <param name="precision">Precisión opcional.</param>
    /// <param name="scale">Escala opcional.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InOutDecimal(string name, decimal? value, byte? precision = null, byte? scale = null) =>
        InOutNumber(name, value, precision, scale);

    /// <summary>
    /// Agrega un Int16 de entrada.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InInt16(string name, short? value) =>
        In(name, OracleDbType.Int16, value);

    /// <summary>
    /// Agrega un Int32 de entrada.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InInt32(string name, int? value) =>
        In(name, OracleDbType.Int32, value);

    /// <summary>
    /// Agrega un Int64 de entrada.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InInt64(string name, long? value) =>
        In(name, OracleDbType.Int64, value);

    /// <summary>
    /// Agrega un Int16 de salida.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall OutInt16(string name) =>
        Out(name, OracleDbType.Int16);

    /// <summary>
    /// Agrega un Int32 de salida.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall OutInt32(string name) =>
        Out(name, OracleDbType.Int32);

    /// <summary>
    /// Agrega un Int64 de salida.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall OutInt64(string name) =>
        Out(name, OracleDbType.Int64);

    /// <summary>
    /// Agrega un BINARY_FLOAT de entrada.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InBinaryFloat(string name, float? value) =>
        In(name, OracleDbType.BinaryFloat, value);

    /// <summary>
    /// Agrega un BINARY_DOUBLE de entrada.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InBinaryDouble(string name, double? value) =>
        In(name, OracleDbType.BinaryDouble, value);

    /// <summary>
    /// Agrega un BINARY_FLOAT de salida.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall OutBinaryFloat(string name) =>
        Out(name, OracleDbType.BinaryFloat);

    /// <summary>
    /// Agrega un BINARY_DOUBLE de salida.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall OutBinaryDouble(string name) =>
        Out(name, OracleDbType.BinaryDouble);

    /// <summary>
    /// Agrega un NVARCHAR2 de entrada.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <param name="size">Tamaño opcional.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InNVarchar2(string name, string? value, int? size = null) =>
        In(name, OracleDbType.NVarchar2, value, size);

    /// <summary>
    /// Agrega un CHAR de entrada.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <param name="size">Tamaño opcional.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InChar(string name, string? value, int? size = null) =>
        In(name, OracleDbType.Char, value, size);

    /// <summary>
    /// Agrega un NCHAR de entrada.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <param name="size">Tamaño opcional.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InNChar(string name, string? value, int? size = null) =>
        In(name, OracleDbType.NChar, value, size);

    /// <summary>
    /// Agrega un NVARCHAR2 de salida.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="size">Tamaño máximo.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall OutNVarchar2(string name, int size) =>
        Out(name, OracleDbType.NVarchar2, size);

    /// <summary>
    /// Agrega un CHAR de salida.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="size">Tamaño máximo.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall OutChar(string name, int size) =>
        Out(name, OracleDbType.Char, size);

    /// <summary>
    /// Agrega un NCHAR de salida.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="size">Tamaño máximo.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall OutNChar(string name, int size) =>
        Out(name, OracleDbType.NChar, size);

    /// <summary>
    /// Agrega un CLOB de entrada.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InClob(string name, string? value) =>
        In(name, OracleDbType.Clob, value);

    /// <summary>
    /// Agrega un NCLOB de entrada.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InNClob(string name, string? value) =>
        In(name, OracleDbType.NClob, value);

    /// <summary>
    /// Agrega un CLOB de salida.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall OutClob(string name) =>
        Out(name, OracleDbType.Clob);

    /// <summary>
    /// Agrega un NCLOB de salida.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall OutNClob(string name) =>
        Out(name, OracleDbType.NClob);

    /// <summary>
    /// Agrega un TIMESTAMP de entrada.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InTimeStamp(string name, DateTime? value) =>
        In(name, OracleDbType.TimeStamp, value);

    /// <summary>
    /// Agrega un TIMESTAMP de salida.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall OutTimeStamp(string name) =>
        Out(name, OracleDbType.TimeStamp);

    /// <summary>
    /// Agrega un TIMESTAMP WITH TIME ZONE de entrada que conserva offset y precisión.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InTimeStampTZ(string name, OracleTimeStampTZ? value) =>
        In(name, OracleDbType.TimeStampTZ, value);

    /// <summary>
    /// Agrega un TIMESTAMP WITH TIME ZONE de salida.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall OutTimeStampTZ(string name) =>
        Out(name, OracleDbType.TimeStampTZ);

    /// <summary>
    /// Agrega un RAW de entrada con una copia del arreglo.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <param name="size">Tamaño opcional.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InRaw(string name, byte[]? value, int? size = null) =>
        In(name, OracleDbType.Raw, value is null ? null : (byte[])value.Clone(), size);

    /// <summary>
    /// Agrega un RAW de salida.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="size">Tamaño máximo.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall OutRaw(string name, int size) =>
        Out(name, OracleDbType.Raw, size);

    /// <summary>
    /// Agrega un BLOB de entrada con una copia del arreglo.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InBlob(string name, byte[]? value) =>
        In(name, OracleDbType.Blob, value is null ? null : (byte[])value.Clone());

    /// <summary>
    /// Agrega un BLOB de salida.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall OutBlob(string name) =>
        Out(name, OracleDbType.Blob);

}
