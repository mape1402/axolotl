using System.Text.Json.Nodes;
using Axolotl.Mesh;
using Axolotl.Mesh.DependencyInjection;
using Axolotl.Mesh.Yaml;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Axolotl.Mesh.Yaml.Tests;

/// <summary>
/// Verifies YAML operation loading without coupling to adapter implementations.
/// </summary>
[TestClass]
public sealed class YamlModuleTests
{
    /// <summary>
    /// Verifies that an unknown adapter kind and its configuration remain intact after loading.
    /// </summary>
    [TestMethod]
    public void LoaderPreservesAdapterNeutralConfiguration()
    {
        var result = new OperationYamlLoader().Load("""
            key: customers.create
            version: 1.0.0
            kind: custom-transport
            adapter:
              endpoint: ${config:ExternalServices:Crm:Endpoint}
              options:
                mode: fast
            """);

        Assert.IsTrue(result.Succeeded);
        Assert.IsNotNull(result.OperationVersion);
        Assert.AreEqual("custom-transport", result.OperationVersion.Kind);
        Assert.AreEqual("custom-transport", result.OperationVersion.AdapterConfiguration.Kind);
        Assert.AreEqual(
            "${config:ExternalServices:Crm:Endpoint}",
            result.OperationVersion.AdapterConfiguration.Settings["endpoint"]?.GetValue<string>());
        Assert.AreEqual(
            "fast",
            result.OperationVersion.AdapterConfiguration.Settings["options"]?["mode"]?.GetValue<string>());
    }

    /// <summary>
    /// Verifies that YAML source registration replaces the default operation provider.
    /// </summary>
    [TestMethod]
    public void UseYamlOperationsRegistersYamlOperationProvider()
    {
        IServiceCollection services = new ServiceCollection();
        services
            .AddAxolotl()
            .UseYamlOperations(yaml => yaml.FromYamlFiles("operations/*.yaml"));

        using var serviceProvider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });

        var options = serviceProvider.GetRequiredService<YamlOperationProviderOptions>();

        Assert.IsInstanceOfType<YamlOperationProvider>(serviceProvider.GetRequiredService<IOperationProvider>());
        Assert.IsNotNull(serviceProvider.GetRequiredService<IOperationYamlLoader>());
        Assert.AreEqual("operations/*.yaml", options.FilePatterns.Single());
    }
}
