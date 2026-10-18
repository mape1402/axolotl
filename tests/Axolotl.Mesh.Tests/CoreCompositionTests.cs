using Axolotl.Mesh;
using Axolotl.Mesh.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Axolotl.Mesh.Tests;

/// <summary>
/// Verifies that the core package composes the engine without optional modules.
/// </summary>
[TestClass]
public sealed class CoreCompositionTests
{
    /// <summary>
    /// Verifies that the core engine resolves its required abstractions.
    /// </summary>
    [TestMethod]
    public void AddAxolotlRegistersEngineAbstractions()
    {
        IServiceCollection services = new ServiceCollection();
        services.AddAxolotl();

        using var serviceProvider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });

        Assert.IsNotNull(serviceProvider.GetRequiredService<IOperationCompiler>());
        Assert.IsNotNull(serviceProvider.GetRequiredService<IAxolotlExecutor>());
        Assert.IsNotNull(serviceProvider.GetRequiredService<IOperationAdapterResolver>());
        Assert.IsNotNull(serviceProvider.GetRequiredService<IOperationTemplateRenderer>());
        Assert.IsNotNull(serviceProvider.GetRequiredService<IOperationDefinitionStore>());
        Assert.IsNotNull(serviceProvider.GetRequiredService<IOperationResolver>());
    }
}
