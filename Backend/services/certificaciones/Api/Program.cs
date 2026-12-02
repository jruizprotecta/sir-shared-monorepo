using SIR.Api.Common;
using SIR.Certificaciones.Application;
using SIR.Certificaciones.Infrastructure;

namespace SIR.Certificaciones.Api;

public sealed class Program
{

    /// <summary>
    /// Evita instancias; el punto de entrada es <see cref="Main"/>.
    /// </summary>
    private Program()
    {
    }

    /// <summary>
    /// Inicia la API de prueba con seguridad JWT y repositorio en memoria.
    /// </summary>
    /// <param name="args">Argumentos de inicio.</param>
    /// <returns>Tarea que finaliza cuando se detiene la API.</returns>
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.AddSIRApi("SIR · Certificaciones");
        builder.Services
            .AddCertificacionesApplication()
            .AddCertificacionesInfrastructure(builder.Environment, builder.Configuration);
        var app = builder.Build();
        app.UseSIRApi();
        await app.RunAsync();
    }
}
