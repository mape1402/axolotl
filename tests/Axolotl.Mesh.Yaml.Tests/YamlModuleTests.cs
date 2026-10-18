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
    /// Verifies that YAML registration adds a YAML definition decoder.
    /// </summary>
    [TestMethod]
    public void UseYamlDefinitionsRegistersYamlOperationDefinitionDecoder()
    {
        IServiceCollection services = new ServiceCollection();
        services
            .AddAxolotl()
            .UseYamlDefinitions();

        using var serviceProvider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });

        var decoder = serviceProvider
            .GetServices<IOperationDefinitionDecoder>()
            .Single();

        Assert.IsInstanceOfType<YamlOperationDefinitionDecoder>(decoder);
        Assert.IsNotNull(serviceProvider.GetRequiredService<IOperationYamlLoader>());
    }
}
