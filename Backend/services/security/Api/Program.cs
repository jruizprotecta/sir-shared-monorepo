using SIR.Security.Application;
using SIR.Security.Infrastructure;
using SIR.ServiceDefaults.Hosting;

namespace SIR.Security.Api;

public sealed class Program
{

    /// <summary>
    /// Evita instancias; el punto de entrada es <see cref="Main"/>.
    /// </summary>
    private Program()
    {
    }

    /// <summary>
    /// Inicia el emisor de tokens o, con <c>hash-secret [secreto]</c>, genera el alta de un secreto y termina.
    /// </summary>
    /// <param name="args">Argumentos de inicio del proceso.</param>
    /// <returns>Tarea que finaliza al detener el servicio.</returns>
    public static async Task Main(string[] args)
    {
        if (args is ["hash-secret", ..])
        {
            SecretTool.Run(args);
            return;
        }

        var builder = WebApplication.CreateBuilder(args);
        builder.AddSIRServiceDefaults("SIR · Seguridad (tokens M2M)");
        builder.Services
            .AddSecurityApplication()
            .AddSecurityInfrastructure(builder.Configuration, builder.Environment);
        var app = builder.Build();
        app.UseSIRServiceDefaults();
        await app.RunAsync();
    }
}
