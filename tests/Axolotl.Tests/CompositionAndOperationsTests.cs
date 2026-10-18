using System.Text.Json.Nodes;
using Axolotl.Mesh;
using Axolotl.Mesh.Configuration;
using Axolotl.Mesh.DependencyInjection;
using Axolotl.Mesh.Storage.FileSystem.DependencyInjection;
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
    /// Verifies that the clean builder API registers core services and transport capabilities.
    /// </summary>
    [TestMethod]
    public void AddAxolotlBuilderRegistersCoreAndAdapterServices()
    {
        IServiceCollection services = new ServiceCollection();
        services
            .AddAxolotl()
            .UseHttp()
            .UseSoap();

        using var serviceProvider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });

        Assert.IsNotNull(serviceProvider.GetRequiredService<IOperationCompiler>());
        Assert.IsNotNull(serviceProvider.GetRequiredService<IAxolotlExecutor>());
        Assert.IsNotNull(serviceProvider.GetRequiredService<IOperationResolver>());
        Assert.IsNotNull(serviceProvider.GetRequiredService<IOperationAdapterResolver>().Resolve("http"));
        Assert.IsNotNull(serviceProvider.GetRequiredService<IOperationAdapterResolver>().Resolve("soap"));
    }

    /// <summary>
    /// Verifies that the operation resolver loads and compiles operations from configured YAML files.
    /// </summary>
    [TestMethod]
    public async Task OperationResolverLoadsYamlFilesFromConfiguration()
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
                .UseYamlDefinitions()
                .UseFileSystemStorage(storage => storage
                    .FromFiles(Path.Combine(directory.FullName, "*.yaml")))
                .UseHttp();

            using var serviceProvider = services.BuildServiceProvider(new ServiceProviderOptions
            {
                ValidateOnBuild = true,
                ValidateScopes = true
            });

            var resolver = serviceProvider.GetRequiredService<IOperationResolver>();
            var operation = await resolver.ResolveAsync("customers.create");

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
    /// Verifies that the core preserves application-provided mapping and validation implementations.
    /// </summary>
    [TestMethod]
    public void AddAxolotlPreservesApplicationProvidedExtensions()
    {
        IServiceCollection services = new ServiceCollection();
        services.AddSingleton<IOperationPayloadMapper, FakeMapper>();
        services.AddSingleton<IOperationPayloadValidator, FakeValidator>();
        services
            .AddAxolotl();

        using var serviceProvider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });

        Assert.IsInstanceOfType<FakeMapper>(
            serviceProvider.GetRequiredService<IOperationPayloadMapper>());
        Assert.IsInstanceOfType<FakeValidator>(
            serviceProvider.GetRequiredService<IOperationPayloadValidator>());
    }

    private sealed class FakeMapper : IOperationPayloadMapper
    {
        public ValueTask<OperationMappingResult> MapAsync(
            OperationMappingRequest request,
            CancellationToken cancellationToken)
        {
            return ValueTask.FromResult(OperationMappingResult.Success(request.Payload?.DeepClone()));
        }
    }

    private sealed class FakeValidator : IOperationPayloadValidator
    {
        public ValueTask<OperationValidationResult> ValidateAsync(
            OperationValidationRequest request,
            CancellationToken cancellationToken)
        {
            return ValueTask.FromResult(OperationValidationResult.Success);
        }
    }
}
