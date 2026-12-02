using System.Data;
using System.Globalization;
using Oracle.ManagedDataAccess.Client;
using SIR.Data.Oracle;
using SIR.SharedKernel.Time;

namespace SIR.Certificaciones.Tests.Fakes;

// Doble de prueba exclusivo para xUnit: valida el flujo completo del adaptador sin depender de una BD externa.
public sealed class FakeOracleExecutor : IOracleExecutor
{
    private readonly object gate = new();
    private readonly List<Dictionary<string, object?>> certificates =
    [
        new()
        {
            ["NUM_POLIZA"] = "0000000001",
            ["NUM_ENDOSO"] = 1m,
            ["NUM_ORDEN"] = 1m,
            ["FEC_INICER"] = "20260101",
            ["FEC_TERCER"] = "20261231",
            ["COD_FRECUENCIA"] = "ANUAL",
            ["GLS_NOMINSTITUCION"] = "INSTITUTO PRUEBA",
            ["FEC_RECCIA"] = "20260101",
            ["FEC_INGCIA"] = "20260101",
            ["FEC_EFECTO"] = "20260101",
            ["IND_DNI"] = "S",
            ["IND_DJU"] = null,
            ["IND_PES"] = null,
            ["IND_BNO"] = null,
            ["EST_ACT"] = "1",
            ["FEC_MAXCONT"] = "20261231",
            ["NUM_CARGAS"] = 1m,
        },
    ];

    /// <summary>
    /// Ejecuta la rutina simulada de prueba bajo bloqueo del almacén en memoria.
    /// </summary>
    /// <param name="call">Especificación con el nombre y los parámetros de la rutina.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Resultado Oracle simulado para pruebas.</returns>
    public Task<OracleResult> ExecuteAsync(OracleCallSpec call, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate) return Task.FromResult(Execute(call));
    }

    /// <summary>
    /// Crea una sesión transaccional de prueba con respaldo para restaurar estado si no se confirma.
    /// </summary>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Sesión delegada con soporte de commit y rollback.</returns>
    public Task<IOracleSession> BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        List<Dictionary<string, object?>> snapshot;
        lock (gate) snapshot = certificates.Select(x => new Dictionary<string, object?>(x)).ToList();
        return Task.FromResult<IOracleSession>(new DelegatingOracleSession(this, () =>
        {
            lock (gate)
            {
                certificates.Clear();
                certificates.AddRange(snapshot);
            }
        }));
    }

    /// <summary>
    /// Despacha las 5 rutinas de PKG_API_CERTIFICADO_EST con el contrato real observado en Oracle.
    /// </summary>
    /// <param name="call">Especificación de la llamada construida por el adaptador.</param>
    /// <returns>Resultado Oracle simulado.</returns>
    private OracleResult Execute(OracleCallSpec call)
    {
        var input = call.Parameters
            .Where(p => p.Direction is ParameterDirection.Input or ParameterDirection.InputOutput)
            .ToDictionary(p => p.Name, p => p.Value, StringComparer.OrdinalIgnoreCase);

        string Text(params string[] names)
        {
            foreach (var name in names)
            {
                if (input.TryGetValue(name, out var value))
                    return Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
            }
            return "";
        }

        decimal Num(params string[] names) =>
            decimal.TryParse(Text(names), NumberStyles.Number, CultureInfo.InvariantCulture, out var number) ? number : 0m;

        var routine = call.Name.Split('.')[^1].ToUpperInvariant();
        var policy = Text("p_ivnum_poliza", "p_idnumpoliza").PadLeft(10, '0');
        var order = Num("p_innum_orden", "p_idnum_orden", "p_idnumorden");
        var error = 0m;
        object? returned = null;
        var rows = new List<Dictionary<string, object?>>();

        switch (routine)
        {
            case "SP_LST_CERT_ESTUDIO":
                rows = certificates
                    .Where(x => Equals(x["NUM_POLIZA"], policy) && Convert.ToDecimal(x["NUM_ORDEN"]) == order)
                    .Select(x => new Dictionary<string, object?>(x))
                    .ToList();
                break;

            case "FN_VAL_BEN_EXISTE_CERT":
                returned = certificates.FirstOrDefault(row =>
                    Equals(row["NUM_POLIZA"], policy)
                    && Convert.ToDecimal(row["NUM_ORDEN"]) == order
                    && Equals(row["FEC_INICER"], Text("p_ivfec_inicer")))?["FEC_TERCER"];
                break;

            case "SP_LST_ANTECEDENTES_CERT":
                rows = certificates
                    .Where(x => Equals(x["NUM_POLIZA"], policy) && Convert.ToDecimal(x["NUM_ORDEN"]) == order)
                    .Select(x => new Dictionary<string, object?>(x)
                    {
                        ["COD_TIPO"] = "EST",
                        ["COD_INDRELIQUIDAR"] = "S",
                        ["FEC_INICER"] = FormatReportDate(x["FEC_INICER"]),
                        ["FEC_TERCER"] = FormatReportDate(x["FEC_TERCER"]),
                        ["FEC_RECCIA"] = FormatReportDate(x["FEC_RECCIA"]),
                        ["FEC_INGCIA"] = FormatReportDate(x["FEC_INGCIA"]),
                        ["FEC_EFECTO"] = FormatReportDate(x["FEC_EFECTO"]),
                    })
                    .ToList();
                break;

            case "SP_UPSERT_CERT_ESTUDIO":
                var start = Text("p_ivfec_inicer");
                var today = LimaTime.Now(TimeProvider.System).ToString("yyyyMMdd", CultureInfo.InvariantCulture);
                var saved = new Dictionary<string, object?>
                {
                    ["NUM_POLIZA"] = policy,
                    ["NUM_ORDEN"] = order,
                    ["NUM_ENDOSO"] = Num("p_innum_endoso"),
                    ["FEC_INICER"] = start,
                    ["FEC_TERCER"] = Text("p_ivfec_tercer"),
                    ["COD_FRECUENCIA"] = "ANUAL",
                    ["GLS_NOMINSTITUCION"] = Text("p_ivinstitucion").Trim().ToUpperInvariant(),
                    ["FEC_RECCIA"] = Text("p_ivfecrecep"),
                    ["FEC_INGCIA"] = today,
                    ["FEC_EFECTO"] = Text("p_ivfecefecto"),
                    ["IND_DNI"] = Num("p_iddni") == 1m ? "S" : null,
                    ["IND_DJU"] = Num("p_iddju") == 1m ? "S" : null,
                    ["IND_PES"] = Num("p_idpes") == 1m ? "S" : null,
                    ["IND_BNO"] = Num("p_idbno") == 1m ? "S" : null,
                    ["EST_ACT"] = Text("p_inestactivo"),
                    ["FEC_MAXCONT"] = Text("p_ivfec_maxcont"),
                    ["NUM_CARGAS"] = 1m,
                };
                certificates.RemoveAll(x =>
                    Equals(x["NUM_POLIZA"], policy)
                    && Convert.ToDecimal(x["NUM_ORDEN"]) == order
                    && Equals(x["FEC_INICER"], start));
                certificates.Add(saved);
                break;

            case "SP_LST_BENEFICIARIOS_18_CONEST":
                rows.Add(new Dictionary<string, object?>
                {
                    ["NUM_POLIZA"] = "0000000001",
                    ["COD_TIPPENSION"] = "08",
                    ["NUM_ORDEN"] = 1m,
                    ["NOMBEN"] = "PERSONA PRUEBA UNITARIA",
                    ["FEC_INICER"] = "20260101",
                    ["FEC_TERCER"] = "20261231",
                    ["FEC_NACBEN"] = "20060101",
                    ["EDAD"] = "20",
                    ["EST_ACT"] = "1",
                    ["IND_DNI"] = "S",
                    ["IND_DJU"] = null,
                    ["IND_PES"] = null,
                    ["IND_BNO"] = null,
                    ["COD_TIPO"] = "EST",
                });
                break;

            default:
                throw new InvalidOperationException($"Rutina sin doble de prueba: {routine}.");
        }

        var outputs = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        var cursors = new Dictionary<string, IReadOnlyList<OracleRow>>(StringComparer.OrdinalIgnoreCase);
        foreach (var parameter in call.Parameters.Where(p => p.Direction != ParameterDirection.Input))
        {
            if (parameter.Type == OracleDbType.RefCursor)
            {
                var columns = Columns(routine);
                cursors[parameter.Name] = rows.Select(row => new OracleRow(
                    columns.Length == 0
                        ? row
                        : row.Where(x => columns.Contains(x.Key)))).ToArray();
            }
            else if (parameter.Direction == ParameterDirection.ReturnValue)
            {
                outputs[parameter.Name] = returned;
            }
            else
            {
                outputs[parameter.Name] = parameter.Name.Contains("MSJERROR", StringComparison.OrdinalIgnoreCase)
                    ? error == 0 ? null : "Detalle técnico de prueba"
                    : parameter.Name.Contains("NUMERROR", StringComparison.OrdinalIgnoreCase) ? error : 1m;
            }
        }

        return new OracleResult(outputs, cursors);
    }

    /// <summary>
    /// Convierte una fecha YYYYMMDD al formato DD/MM/YYYY que proyecta sp_lst_antecedentes_cert.
    /// </summary>
    /// <param name="value">Valor de fecha almacenado.</param>
    /// <returns>Fecha formateada en DD/MM/YYYY o nulo.</returns>
    private static string? FormatReportDate(object? value) =>
        value is string text && DateOnly.TryParseExact(text, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
            : value as string;

    /// <summary>
    /// Selecciona las columnas exactas proyectadas por cada cursor de PKG_API_CERTIFICADO_EST.
    /// </summary>
    /// <param name="routine">Nombre de la rutina en mayúsculas.</param>
    /// <returns>Columnas del cursor.</returns>
    private static string[] Columns(string routine) => routine switch
    {
        "SP_LST_CERT_ESTUDIO" =>
        [
            "NUM_POLIZA",
            "NUM_ENDOSO",
            "NUM_ORDEN",
            "FEC_INICER",
            "FEC_TERCER",
            "COD_FRECUENCIA",
            "GLS_NOMINSTITUCION",
            "FEC_RECCIA",
            "FEC_INGCIA",
            "FEC_EFECTO",
            "IND_DNI",
            "IND_DJU",
            "IND_PES",
            "IND_BNO",
            "EST_ACT",
            "FEC_MAXCONT",
            "NUM_CARGAS",
        ],
        "SP_LST_ANTECEDENTES_CERT" =>
        [
            "NUM_POLIZA",
            "NUM_ENDOSO",
            "NUM_ORDEN",
            "COD_TIPO",
            "FEC_INICER",
            "FEC_TERCER",
            "FEC_RECCIA",
            "FEC_INGCIA",
            "FEC_EFECTO",
            "GLS_NOMINSTITUCION",
            "COD_INDRELIQUIDAR",
            "IND_DNI",
            "IND_DJU",
            "IND_PES",
            "IND_BNO",
            "EST_ACT",
        ],
        "SP_LST_BENEFICIARIOS_18_CONEST" =>
        [
            "NUM_POLIZA",
            "COD_TIPPENSION",
            "NUM_ORDEN",
            "NOMBEN",
            "FEC_INICER",
            "FEC_TERCER",
            "FEC_NACBEN",
            "EDAD",
            "EST_ACT",
            "IND_DNI",
            "IND_DJU",
            "IND_PES",
            "IND_BNO",
            "COD_TIPO",
        ],
        _ => [],
    };
}
