using System.Text.Json.Nodes;
using System.Net.Http.Json;
using Axolotl.Mesh;
using Axolotl.Mesh.ButterMorph.DependencyInjection;
using Axolotl.Mesh.Crabalidator.DependencyInjection;
using Axolotl.Mesh.DependencyInjection;
using Axolotl.Mesh.Management;
using Axolotl.Mesh.OctoMap.DependencyInjection;
using Axolotl.Mesh.Observability;
using Axolotl.Mesh.Observability.DependencyInjection;
using Axolotl.Mesh.Storage.EntityFrameworkCore;
using Axolotl.Mesh.Storage.EntityFrameworkCore.DependencyInjection;
using Axolotl.Mesh.Storage.FileSystem;
using Axolotl.Mesh.Storage.FileSystem.DependencyInjection;
using Axolotl.Mesh.Yaml;
using Crabalidator;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OctoMap;
using Axolotl.Mesh.WebUI;
using Axolotl.Mesh.WebUI.DependencyInjection;

namespace Axolotl.Mesh.Integration.Tests;

/// <summary>
/// Verifies modular operation definitions, storage, and optional pipeline providers.
/// </summary>
[TestClass]
public sealed class DefinitionStorageAndPipelineTests
{
    /// <summary>
    /// Verifies optional observability and Entity Framework Core modules compose with singleton engine services.
    /// </summary>
    [TestMethod]
    public void OptionalModuleRegistrationsUseCompatibleServiceLifetimes()
    {
        IServiceCollection services = new ServiceCollection();
        services.AddPooledDbContextFactory<TestHostDbContext>(options =>
            options.UseSqlite("Data Source=axolotl-registration.db"));
        var axolotl = services
            .AddAxolotl()
            .UseObservability()
            .UseEntityFrameworkStorage<TestHostDbContext>();

        Assert.ThrowsException<InvalidOperationException>(() => axolotl.UseFileSystemStorage(storage =>
            storage.InDirectory(Path.GetTempPath())));

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });

        Assert.IsInstanceOfType<EntityFrameworkOperationDefinitionStore>(
            provider.GetRequiredService<IOperationDefinitionStore>());
        Assert.IsNotNull(provider.GetRequiredService<IOperationExecutionObserver>());
        Assert.IsFalse(typeof(AxolotlDbContext).IsAbstract);
        Assert.IsFalse(typeof(AxolotlDbContext).IsSealed);
    }

    /// <summary>
    /// Verifies that a file system store resolves, caches, invalidates, and manages YAML definitions.
    /// </summary>
    [TestMethod]
    public async Task FileSystemStoreResolverAndManagementWorkTogether()
    {
        var directory = Directory.CreateTempSubdirectory("axolotl-definition-store-");
        try
        {
            var store = new FileSystemOperationDefinitionStore(new FileSystemOperationDefinitionStoreOptions
            {
                RootDirectory = directory.FullName,
                FilePatterns = { Path.Combine(directory.FullName, "*.yaml") }
            });
            var decoders = new OperationDefinitionDecoderRegistry(
            [
                new YamlOperationDefinitionDecoder(new OperationYamlLoader())
            ]);
            var resolver = new DefaultOperationResolver(store, decoders, new DefaultOperationCompiler());
            var management = new OperationDefinitionManagementService(
                store,
                decoders,
                new DefaultOperationCompiler(),
                resolver);
            Assert.ThrowsException<ArgumentNullException>(() => new OperationDefinitionManagementService(
                null!,
                decoders,
                new DefaultOperationCompiler(),
                resolver));
            Assert.ThrowsException<ArgumentNullException>(() => new OperationDefinitionManagementService(
                store,
                null!,
                new DefaultOperationCompiler(),
                resolver));
            Assert.ThrowsException<ArgumentNullException>(() => new OperationDefinitionManagementService(
                store,
                decoders,
                null!,
                resolver));
            Assert.ThrowsException<ArgumentNullException>(() => new OperationDefinitionManagementService(
                store,
                decoders,
                new DefaultOperationCompiler(),
                null!));

            var saved = await management.SaveAsync(new OperationDefinitionWriteRequest
            {
                Id = "customers.create.yaml",
                Format = OperationDefinitionFormat.Yaml,
                Content = CreateYaml("customers.create", "http")
            });
            var cached = await resolver.ResolveAsync("customers.create");
            var missing = await resolver.ResolveAsync("does.not.exist");
            var listed = await ToListAsync(management.ListAsync());
            var inspected = await management.GetAsync(saved.Definition.Id);
            var invalid = await management.ValidateAsync(new OperationDefinitionWriteRequest
            {
                Id = "invalid.txt",
                Format = "unknown",
                Content = "content"
            });
            var invalidYaml = await management.ValidateAsync(new OperationDefinitionWriteRequest
            {
                Id = "invalid.yaml",
                Format = OperationDefinitionFormat.Yaml,
                Content = "key: ["
            });

            Assert.IsTrue(saved.Summary.IsValid);
            Assert.IsNotNull(cached);
            Assert.IsNull(missing);
            Assert.AreEqual(1, listed.Count);
            Assert.IsNotNull(inspected);
            Assert.IsFalse(invalid.IsValid);
            Assert.IsFalse(invalidYaml.IsValid);
            Assert.IsNull(await management.GetAsync("missing"));
            await Assert.ThrowsExceptionAsync<ArgumentException>(async () => await management.GetAsync(" "));
            await Assert.ThrowsExceptionAsync<ArgumentNullException>(async () => await management.SaveAsync(null!));
            Assert.ThrowsException<ArgumentNullException>(() => management.ValidateAsync(null!));

            await management.SaveAsync(new OperationDefinitionWriteRequest
            {
                Id = "customers.create.yaml",
                Format = OperationDefinitionFormat.Yaml,
                Content = CreateYaml("customers.create", "soap")
            });
            var refreshed = await resolver.ResolveAsync("customers.create");
            var deleted = await management.DeleteAsync(saved.Definition.Id);

            Assert.AreEqual("soap", refreshed?.Kind);
            Assert.IsTrue(deleted);
            Assert.IsFalse(await management.DeleteAsync(saved.Definition.Id));
            await Assert.ThrowsExceptionAsync<ArgumentException>(async () => await management.DeleteAsync(" "));
            Assert.ThrowsException<InvalidOperationException>(() => store.UpsertAsync(new OperationDefinitionWriteRequest
            {
                Id = Path.Combine("..", "outside.yaml"),
                Format = OperationDefinitionFormat.Yaml,
                Content = "content"
            }).AsTask().GetAwaiter().GetResult());
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    /// <summary>
    /// Verifies that the Entity Framework Core store remains provider-neutral while supporting revisions and deletion.
    /// </summary>
    [TestMethod]
    public async Task EntityFrameworkCoreStorePersistsDefinitions()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"axolotl-{Guid.NewGuid():N}.db");
        try
        {
            IServiceCollection services = new ServiceCollection();
            services.AddPooledDbContextFactory<TestHostDbContext>(options =>
                options.UseSqlite($"Data Source={databasePath};Pooling=False"));
            services
                .AddAxolotl()
                .UseEntityFrameworkStorage<TestHostDbContext>(ef => ef.Entity(entity =>
                    entity.ToTable("AxolotlDefinitions")));
            await using var provider = services.BuildServiceProvider();
            var hostFactory = provider.GetRequiredService<IDbContextFactory<TestHostDbContext>>();
            await using (var hostContext = await hostFactory.CreateDbContextAsync())
            {
                Assert.IsNull(hostContext.Model.FindEntityType(typeof(OperationDefinitionEntity)));
            }

            var contextFactory = provider.GetRequiredService<IDbContextFactory<AxolotlDbContext>>();
            await using (var context = await contextFactory.CreateDbContextAsync())
            {
                await context.Database.EnsureCreatedAsync();
                Assert.AreEqual("AxolotlDefinitions", context.Model
                    .FindEntityType(typeof(OperationDefinitionEntity))!
                    .GetTableName());
            }

            var store = provider.GetRequiredService<IOperationDefinitionStore>();
            Assert.AreEqual(0, (await ToListAsync(store.ReadAsync())).Count);

            var first = await store.UpsertAsync(new OperationDefinitionWriteRequest
            {
                Id = "customers.create",
                Format = OperationDefinitionFormat.Yaml,
                Content = CreateYaml("customers.create", "http"),
                Metadata = new Dictionary<string, string> { ["owner"] = "tests" }
            });
            var second = await store.UpsertAsync(new OperationDefinitionWriteRequest
            {
                Id = "customers.create",
                Format = OperationDefinitionFormat.Yaml,
                Content = CreateYaml("customers.create", "soap")
            });
            var definitions = await ToListAsync(store.ReadAsync());
            var filteredDefinitions = await ToListAsync(store.ReadAsync(new OperationDefinitionFilter
            {
                OperationKey = "customers.create"
            }));
            var whitespaceFilteredDefinitions = await ToListAsync(store.ReadAsync(new OperationDefinitionFilter
            {
                OperationKey = " "
            }));

            Assert.AreEqual(1L, first.Revision);
            Assert.AreEqual(2L, second.Revision);
            Assert.AreEqual("soap", definitions.Single().Content.Contains("kind: soap", StringComparison.Ordinal) ? "soap" : "http");
            Assert.AreEqual(1, filteredDefinitions.Count);
            Assert.AreEqual(1, whitespaceFilteredDefinitions.Count);
            using var cancellation = new CancellationTokenSource();
            await cancellation.CancelAsync();
            await Assert.ThrowsExceptionAsync<OperationCanceledException>(async () =>
                await ToListAsync(store.ReadAsync(cancellationToken: cancellation.Token)));
            Assert.IsTrue(await store.DeleteAsync("customers.create"));
            Assert.IsFalse(await store.DeleteAsync("customers.create"));
            Assert.AreEqual(0, (await ToListAsync(store.ReadAsync())).Count);

            await using (var context = await contextFactory.CreateDbContextAsync())
            {
                context.OperationDefinitions.Add(new OperationDefinitionEntity
                {
                    Id = new OperationDefinitionId("01JESBKNB9HHMX9P1F4FDTQH7C"),
                    DefinitionKey = "legacy.operation",
                    Format = OperationDefinitionFormat.Yaml,
                    Content = CreateYaml("legacy.operation", "http"),
                    Revision = 1,
                    UpdatedAtUtc = DateTimeOffset.UtcNow,
                    MetadataJson = "null"
                });
                await context.SaveChangesAsync();
            }

            var legacy = (await ToListAsync(store.ReadAsync())).Single();
            Assert.AreEqual(0, legacy.Metadata.Count);
        }
        finally
        {
            if (File.Exists(databasePath))
            {
                File.Delete(databasePath);
            }
        }
    }

    /// <summary>
    /// Verifies definition store guards, file pattern de-duplication, relative identifiers, and format resolution.
    /// </summary>
    [TestMethod]
    public async Task DefinitionStoresHandleBoundaryConfiguration()
    {
        Assert.ThrowsException<ArgumentNullException>(() => new EntityFrameworkOperationDefinitionStore(null!, new AxolotlEntityFrameworkStorageOptions()));
        Assert.ThrowsException<ArgumentNullException>(() => new EntityFrameworkOperationDefinitionStore(
            new ThrowingDbContextFactory(), null!));
        Assert.ThrowsException<ArgumentNullException>(() => new FileSystemOperationDefinitionStore(null!));
        Assert.ThrowsException<ArgumentNullException>(() => new FileSystemOperationDefinitionStoreBuilder(null!));

        var directory = Directory.CreateTempSubdirectory("axolotl-storage-boundary-");
        try
        {
            var options = new FileSystemOperationDefinitionStoreOptions
            {
                RootDirectory = string.Concat(directory.FullName, Path.DirectorySeparatorChar)
            };
            var builder = new FileSystemOperationDefinitionStoreBuilder(options);
            Assert.ThrowsException<ArgumentException>(() => builder.InDirectory(" "));
            Assert.ThrowsException<ArgumentNullException>(() => builder.FromFiles(null!));
            builder.FromFiles(" ", Path.Combine(directory.FullName, "missing", "*.yaml"));
            builder.FromFiles(
                Path.Combine(directory.FullName, "*.yaml"),
                Path.Combine(directory.FullName, "*.yaml"),
                Path.Combine(directory.FullName, "*.json"),
                string.Concat(directory.FullName, Path.DirectorySeparatorChar));

            var store = new FileSystemOperationDefinitionStore(options);
            var absoluteYamlPath = Path.Combine(directory.FullName, "absolute.yaml");
            await store.UpsertAsync(new OperationDefinitionWriteRequest
            {
                Id = absoluteYamlPath,
                Format = OperationDefinitionFormat.Yaml,
                Content = "key: absolute"
            });
            await store.UpsertAsync(new OperationDefinitionWriteRequest
            {
                Id = "plain.json",
                Format = "json",
                Content = "{}"
            });

            var definitions = await ToListAsync(store.ReadAsync());
            CollectionAssert.AreEquivalent(
                new[] { "absolute.yaml", "plain.json" },
                definitions.Select(definition => definition.Id).ToArray());
            Assert.AreEqual("json", definitions.Single(definition => definition.Id.EndsWith(".json", StringComparison.Ordinal)).Format);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    /// <summary>
    /// Verifies that ButterMorph maps and validates definition-provided DSL documents.
    /// </summary>
    [TestMethod]
    public async Task ButterMorphProviderMapsAndValidatesDefinitionDsl()
    {
        IServiceCollection services = new ServiceCollection();
        services.AddAxolotl().UseButterMorph();
        await using var provider = services.BuildServiceProvider();
        var mapper = provider.GetRequiredService<IOperationPayloadMapperResolver>();
        var validator = provider.GetRequiredService<IOperationPayloadValidatorResolver>();

        var mapping = await mapper.MapAsync(new OperationMappingRequest
        {
            Operation = CreateCompiledOperation(),
            Stage = OperationMappingStage.Request,
            Mapping = new OperationMappingReference
            {
                Id = "customer-map",
                Provider = "buttermorph",
                Snapshot = new JsonObject
                {
                    ["dsl"] = "target { externalName: $source.name }"
                }
            },
            Payload = JsonNode.Parse("{\"name\":\"Ada\"}")
        }, CancellationToken.None);
        var validation = await validator.ValidateAsync(new OperationValidationRequest
        {
            Operation = CreateCompiledOperation(),
            Target = OperationValidationTarget.Input,
            Validations =
            [
                new OperationValidationReference
                {
                    Id = "quantity-check",
                    Provider = "buttermorph",
                    Snapshot = new JsonObject
                    {
                        ["dsl"] = "validate { assert gt($source.quantity, 10): \"Quantity must be greater than ten\" }"
                    }
                }
            ],
            Payload = JsonNode.Parse("{\"quantity\":2}")
        }, CancellationToken.None);

        Assert.IsTrue(mapping.Succeeded);
        Assert.AreEqual("Ada", mapping.Payload?["externalName"]?.GetValue<string>());
        Assert.IsFalse(validation.Succeeded);
        Assert.AreEqual(OperationErrorCode.ValidationFailed, validation.Errors.Single().Code);
    }

    /// <summary>
    /// Verifies that typed OctoMap and Crabalidator registrations run through the neutral pipeline.
    /// </summary>
    [TestMethod]
    public async Task CodeFirstProvidersMapAndValidateTypedModels()
    {
        IServiceCollection services = new ServiceCollection();
        services
            .AddAxolotl()
            .UseOctoMap(mappings => mappings
                .Configure(registration => registration.AddProfile<TestMapProfile>())
                .Map<TestSource, TestDestination>("test-map"))
            .UseCrabalidator(validations => validations
                .Configure(registration => registration.AddValidator<TestSourceValidator>())
                .Validate<TestSource>("test-validation"));
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });
        var mapper = provider.GetRequiredService<IOperationPayloadMapperResolver>();
        var validator = provider.GetRequiredService<IOperationPayloadValidatorResolver>();
        var source = new TestSource { Name = string.Empty };

        var mapped = await mapper.MapAsync(new OperationMappingRequest
        {
            Operation = CreateCompiledOperation(),
            Stage = OperationMappingStage.Request,
            Mapping = new OperationMappingReference { Id = "test-map", Provider = "octomap" },
            SourceModel = new TestSource { Name = "Ada" }
        }, CancellationToken.None);
        var validated = await validator.ValidateAsync(new OperationValidationRequest
        {
            Operation = CreateCompiledOperation(),
            Target = OperationValidationTarget.Input,
            Validations = [new OperationValidationReference { Id = "test-validation", Provider = "crabalidator" }],
            SourceModel = source
        }, CancellationToken.None);
        var unknownMapping = await mapper.MapAsync(new OperationMappingRequest
        {
            Operation = CreateCompiledOperation(),
            Stage = OperationMappingStage.Request,
            Mapping = new OperationMappingReference { Id = "missing", Provider = "octomap" },
            SourceModel = source
        }, CancellationToken.None);

        Assert.IsTrue(mapped.Succeeded);
        Assert.AreEqual("Ada", mapped.Payload?["name"]?.GetValue<string>());
        Assert.IsFalse(validated.Succeeded);
        Assert.IsFalse(unknownMapping.Succeeded);
    }

    /// <summary>
    /// Verifies that telemetry observation accepts executions with and without correlation identifiers.
    /// </summary>
    [TestMethod]
    public async Task TelemetryObserverObservesLifecycle()
    {
        using var observer = new AxolotlExecutionTelemetryObserver();
        var operation = CreateCompiledOperation();
        var context = new OperationExecutionContext();
        await observer.OnStartedAsync(new OperationExecutionStarted { Operation = operation, Context = context }, CancellationToken.None);
        await observer.OnCompletedAsync(new OperationExecutionCompleted
        {
            Operation = operation,
            Context = context,
            Result = new OperationExecutionResult
            {
                Status = OperationExecutionStatus.Failed,
                Duration = TimeSpan.FromMilliseconds(4),
                Error = new OperationError { Code = OperationErrorCode.AdapterExecutionFailed, Message = "failure" }
            }
        }, CancellationToken.None);
    }

    /// <summary>
    /// Verifies that the WebUI maps a functional management surface over the shared management service.
    /// </summary>
    [TestMethod]
    public async Task WebUiListsAndSavesDefinitions()
    {
        var directory = Directory.CreateTempSubdirectory("axolotl-webui-");
        try
        {
            var builder = WebApplication.CreateSlimBuilder();
            builder.WebHost.UseTestServer();
            builder.Services
                .AddAxolotl()
                .UseYamlDefinitions()
                .UseFileSystemStorage(storage => storage
                    .InDirectory(directory.FullName)
                    .FromFiles(Path.Combine(directory.FullName, "*.yaml")))
                .UseWebUi();
            await using var application = builder.Build();
            application.MapAxolotlWebUi();
            await application.StartAsync();
            var client = application.GetTestClient();

            var page = await client.GetStringAsync("/axolotl/");
            var put = await client.PutAsJsonAsync("/axolotl/api/definitions/web.yaml", new
            {
                format = "yaml",
                content = CreateYaml("web.operation", "http")
            });
            var list = await client.GetStringAsync("/axolotl/api/definitions");
            var definition = await client.GetAsync("/axolotl/api/definitions/web.yaml");
            var missingDefinition = await client.GetAsync("/axolotl/api/definitions/missing.yaml");
            var execute = await client.PostAsJsonAsync("/axolotl/api/execute", new
            {
                operationKey = "web.operation",
                payload = new { id = "1" }
            });
            var delete = await client.DeleteAsync("/axolotl/api/definitions/web.yaml");
            var missingDelete = await client.DeleteAsync("/axolotl/api/definitions/web.yaml");

            Assert.IsTrue(page.Contains("Axolotl Operations", StringComparison.Ordinal));
            Assert.IsTrue(put.IsSuccessStatusCode);
            Assert.IsTrue(list.Contains("web.operation", StringComparison.Ordinal));
            Assert.IsTrue(definition.IsSuccessStatusCode);
            Assert.AreEqual(System.Net.HttpStatusCode.NotFound, missingDefinition.StatusCode);
            Assert.IsTrue(execute.IsSuccessStatusCode);
            Assert.AreEqual(System.Net.HttpStatusCode.NoContent, delete.StatusCode);
            Assert.AreEqual(System.Net.HttpStatusCode.NotFound, missingDelete.StatusCode);
            await application.StopAsync();
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static CompiledOperation CreateCompiledOperation()
    {
        return new CompiledOperation
        {
            OperationKey = "test.operation",
            Version = "1.0.0",
            Kind = "test",
            AdapterConfiguration = new AdapterConfiguration
            {
                Kind = "test",
                Settings = new JsonObject()
            },
            Checksum = "test"
        };
    }

    private static string CreateYaml(string key, string kind)
    {
        return $$"""
            key: {{key}}
            version: 1.0.0
            kind: {{kind}}
            adapter: {}
            """;
    }

    private static async Task<List<T>> ToListAsync<T>(IAsyncEnumerable<T> source)
    {
        var values = new List<T>();
        await foreach (var value in source)
        {
            values.Add(value);
        }

        return values;
    }

    private sealed class TestHostDbContext : DbContext
    {
        public TestHostDbContext(DbContextOptions<TestHostDbContext> options)
            : base(options)
        {
        }
    }

    private sealed class ThrowingDbContextFactory : IDbContextFactory<AxolotlDbContext>
    {
        public AxolotlDbContext CreateDbContext() => throw new NotSupportedException();

        public Task<AxolotlDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }

    /// <summary>
    /// Represents the source model used by code-first provider tests.
    /// </summary>
    public sealed class TestSource
    {
        /// <summary>
        /// Gets the source name.
        /// </summary>
        public required string Name { get; init; }
    }

    /// <summary>
    /// Represents the destination model used by code-first provider tests.
    /// </summary>
    public sealed class TestDestination
    {
        /// <summary>
        /// Gets the destination name.
        /// </summary>
        public required string Name { get; init; }
    }

    /// <summary>
    /// Defines the test OctoMap profile.
    /// </summary>
    public sealed class TestMapProfile : OctoMapProfile
    {
        /// <inheritdoc />
        public override void Configure(IOctoMapConfigurationBuilder builder)
        {
            builder.CreateMap<TestSource, TestDestination>();
        }
    }

    /// <summary>
    /// Defines the test Crabalidator validator.
    /// </summary>
    public sealed class TestSourceValidator : CrabValidator<TestSource>
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="TestSourceValidator"/> class.
        /// </summary>
        public TestSourceValidator()
        {
            RuleFor(source => source.Name).NotEmpty();
        }
    }
}
