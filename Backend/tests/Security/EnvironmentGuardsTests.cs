using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;
using SIR.Security.Infrastructure;

namespace SIR.Security.Tests;

public sealed class EnvironmentGuardsTests
{
    [Theory]
    [InlineData("InMemory", "Certificate")]
    [InlineData("SqlServer", "Ephemeral")]
    public void Production_rechaza_almacen_en_memoria_y_firma_efimera(string store, string signing)
    {
        var environment = new Mock<IHostEnvironment>();
        environment.SetupGet(e => e.EnvironmentName).Returns(Environments.Production);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["SecurityApi:Issuer"] = "https://sir.test",
            ["SecurityApi:Store"] = store,
            ["SecurityApi:Signing:Source"] = signing,
        }).Build();

        Assert.Throws<InvalidOperationException>(() => new ServiceCollection()
            .AddSecurityInfrastructure(configuration, environment.Object));
    }
}
