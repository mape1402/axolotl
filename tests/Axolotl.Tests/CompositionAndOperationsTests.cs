using System.Text.Json.Nodes;
using Axolotl.Mesh;
using Axolotl.Mesh.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Axolotl.Tests;

/// <summary>
/// Verifies Axolotl composition and operation loading.
/// </summary>
[TestClass]
public sealed class CompositionAndOperationsTests
{
    /// <summary>
    /// Verifies that the clean builder API registers core services and HTTP capability.
    /// </summary>
    [TestMethod]
    public void AddAxolotlBuilderRegistersCoreAndHttpServices()
    {
        IServiceCollection services = new ServiceCollection();
        services
            .AddAxolotl()
            .UseHttp();

        using var serviceProvider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });

        Assert.IsNotNull(serviceProvider.GetRequiredService<IOperationCompiler>());
        Assert.IsNotNull(serviceProvider.GetRequiredService<IOperationExecutor>());
        Assert.IsNotNull(serviceProvider.GetRequiredService<IOperationProvider>());
        Assert.IsNotNull(serviceProvider.GetRequiredService<IOperationAdapterResolver>().Resolve("http"));
    }

    /// <summary>
    /// Verifies that the operation provider loads and compiles operations from configured YAML files.
    /// </summary>
    [TestMethod]
    public async Task OperationProviderLoadsYamlFilesFromConfiguration()
    {
        var directory = Directory.CreateTempSubdirectory("axolotl-operations-");
        try
        {
            var operationFile = Path.Combine(directory.FullName, "customers.create.yaml");
            await File.WriteAllTextAsync(operationFile, """
                key: customers.create
                version: 1.0.0
                kind: http
                adapter:
                  method: POST
                  baseUrl: ${config:ExternalApis:Crm:BaseUrl}
                  path: /customers/${input.customerId}
                  expectedStatusCodes: [201]
                """);
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Axolotl:Operations:YamlFiles:0"] = Path.Combine(directory.FullName, "*.yaml")
                })
                .Build();
            IServiceCollection services = new ServiceCollection();
            services.AddSingleton<IConfiguration>(configuration);
            services
                .AddAxolotl()
                .UseOperations(operations => operations.FromConfiguration(configuration, "Axolotl:Operations"))
                .UseHttp();

            using var serviceProvider = services.BuildServiceProvider(new ServiceProviderOptions
            {
                ValidateOnBuild = true,
                ValidateScopes = true
            });

            var provider = serviceProvider.GetRequiredService<IOperationProvider>();
            var operation = await provider.GetAsync("customers.create");

            Assert.IsNotNull(operation);
            Assert.AreEqual("customers.create", operation.OperationKey);
            Assert.IsTrue(operation.RequiredSecrets.Any(reference =>
                reference.Expression == "${config:ExternalApis:Crm:BaseUrl}"));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    /// <summary>
    /// Verifies that the default resolver reads configuration and environment references.
    /// </summary>
    [TestMethod]
    public async Task DefaultSecretResolverReadsConfigurationAndEnvironmentReferences()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ExternalApis:Crm:BaseUrl"] = "https://crm.example"
            })
            .Build();
        var resolver = new DefaultSecretResolver(configuration);
        var environmentName = $"AXOLOTL_TEST_{Guid.NewGuid():N}";

        try
        {
            Environment.SetEnvironmentVariable(environmentName, "from-env");

            var configValue = await resolver.ResolveAsync(
                SecretReference.Parse("${config:ExternalApis:Crm:BaseUrl}"),
                new OperationExecutionContext(),
                CancellationToken.None);
            var environmentValue = await resolver.ResolveAsync(
                SecretReference.Parse($"${{env.{environmentName}}}"),
                new OperationExecutionContext(),
                CancellationToken.None);

            Assert.AreEqual("https://crm.example", configValue);
            Assert.AreEqual("from-env", environmentValue);
        }
        finally
        {
            Environment.SetEnvironmentVariable(environmentName, null);
        }
    }

    /// <summary>
    /// Verifies that the ButterMorph builder can replace mapper and validator bridge services.
    /// </summary>
    [TestMethod]
    public void UseButterMorphCanRegisterMapperAndValidatorBridges()
    {
        IServiceCollection services = new ServiceCollection();
        services
            .AddAxolotl()
            .UseButterMorph(butterMorph => butterMorph
                .UseMapper<FakeButterMorphMapper>()
                .UseValidator<FakeButterMorphValidator>());

        using var serviceProvider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });

        Assert.IsInstanceOfType<FakeButterMorphMapper>(
            serviceProvider.GetRequiredService<IOperationPayloadMapper>());
        Assert.IsInstanceOfType<FakeButterMorphValidator>(
            serviceProvider.GetRequiredService<IOperationPayloadValidator>());
    }

    private sealed class FakeButterMorphMapper : IOperationPayloadMapper
    {
        public ValueTask<OperationMappingResult> MapAsync(
            OperationMappingRequest request,
            CancellationToken cancellationToken)
        {
            return ValueTask.FromResult(OperationMappingResult.Success(request.Payload?.DeepClone()));
        }
    }

    private sealed class FakeButterMorphValidator : IOperationPayloadValidator
    {
        public ValueTask<OperationValidationResult> ValidateAsync(
            OperationValidationRequest request,
            CancellationToken cancellationToken)
        {
            return ValueTask.FromResult(OperationValidationResult.Success);
        }
    }
}
