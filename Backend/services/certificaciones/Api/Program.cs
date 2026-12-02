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
    /// Inicia el servicio de Certificaciones con seguridad JWT y adaptador Oracle/Demo según configuración.
    /// </summary>
    /// <param name="args">Argumentos de inicio.</param>
    /// <returns>Tarea que finaliza cuando se detiene la API.</returns>
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.AddSIRApi("SIR · Certificaciones");
        builder.Services
            .AddCertificacionesApplication()
            .AddCertificacionesInfrastructure(builder.Configuration, builder.Environment);
        var app = builder.Build();
        app.UseSIRApi();
        await app.RunAsync();
    }
}
