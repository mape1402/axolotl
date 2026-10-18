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

    /// <summary>
    /// Verifies environment, missing configuration, unsupported reference, and argument guard behavior.
    /// </summary>
    [TestMethod]
    public async Task DefaultResolverHandlesAllReferenceKinds()
    {
        const string variableName = "AXOLOTL_CONFIGURATION_TEST_VALUE";
        var previousValue = Environment.GetEnvironmentVariable(variableName);
        try
        {
            Environment.SetEnvironmentVariable(variableName, "environment-value");
            var resolver = new DefaultSecretResolver(null);
            var context = new OperationExecutionContext();

            Assert.AreEqual("environment-value", await resolver.ResolveAsync(
                SecretReference.Parse("${env.AXOLOTL_CONFIGURATION_TEST_VALUE}"),
                context,
                CancellationToken.None));
            Assert.IsNull(await resolver.ResolveAsync(
                SecretReference.Parse("${config:Missing:Value}"),
                context,
                CancellationToken.None));
            Assert.IsNull(await resolver.ResolveAsync(
                SecretReference.Parse("${secret.vault.value}"),
                context,
                CancellationToken.None));
            Assert.IsNull(await resolver.ResolveAsync(
                new SecretReference
                {
                    Kind = (SecretReferenceKind)999,
                    Key = "ignored",
                    Expression = "${unknown.ignored}"
                },
                context,
                CancellationToken.None));
            await Assert.ThrowsExceptionAsync<ArgumentNullException>(async () => await resolver.ResolveAsync(
                null!,
                context,
                CancellationToken.None));
            await Assert.ThrowsExceptionAsync<ArgumentNullException>(async () => await resolver.ResolveAsync(
                SecretReference.Parse("${env.AXOLOTL_CONFIGURATION_TEST_VALUE}"),
                null!,
                CancellationToken.None));
        }
        finally
        {
            Environment.SetEnvironmentVariable(variableName, previousValue);
        }
    }
}
