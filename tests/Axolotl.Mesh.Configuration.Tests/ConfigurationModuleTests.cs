using Axolotl.Mesh;
using Axolotl.Mesh.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Axolotl.Mesh.Configuration.Tests;

/// <summary>
/// Verifies configuration-backed secret resolution.
/// </summary>
[TestClass]
public sealed class ConfigurationModuleTests
{
    /// <summary>
    /// Verifies that configuration expressions resolve through the registered secret resolver.
    /// </summary>
    [TestMethod]
    public async Task UseConfigurationResolvesConfigurationReference()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ExternalServices:Crm:AccessToken"] = "crm-token"
            })
            .Build();
        IServiceCollection services = new ServiceCollection();
        services
            .AddAxolotl()
            .UseConfiguration(configuration);

        using var serviceProvider = services.BuildServiceProvider();
        var resolver = serviceProvider.GetRequiredService<ISecretResolver>();

        var value = await resolver.ResolveAsync(
            SecretReference.Parse("${config:ExternalServices:Crm:AccessToken}"),
            new OperationExecutionContext(),
            CancellationToken.None);

        Assert.AreEqual("crm-token", value);
    }
}
