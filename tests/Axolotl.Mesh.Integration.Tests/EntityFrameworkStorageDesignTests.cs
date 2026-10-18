using Axolotl.Mesh.DependencyInjection;
using Axolotl.Mesh.Storage.EntityFrameworkCore;
using Axolotl.Mesh.Storage.EntityFrameworkCore.DependencyInjection;
using Axolotl.Mesh.Storage.FileSystem.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Axolotl.Mesh.Integration.Tests;

/// <summary>
/// Verifies the provider-neutral design of the Axolotl Entity Framework Core storage module.
/// </summary>
[TestClass]
public sealed class EntityFrameworkStorageDesignTests
{
    /// <summary>
    /// Verifies that the default identifier strategy generates and round-trips 16-byte ULID values.
    /// </summary>
    [TestMethod]
    public void DefaultIdentifierStrategyUsesBinaryUlids()
    {
        var factory = new UlidBinaryOperationDefinitionIdFactory();
        var identifier = factory.Create();
        var converter = factory.CreateConverter();

        var binary = (byte[])converter.ConvertToProvider(identifier)!;
        var restored = (OperationDefinitionId)converter.ConvertFromProvider(binary)!;

        Assert.AreEqual(16, binary.Length);
        Assert.AreEqual(identifier, restored);
        Assert.AreEqual(identifier.Value, identifier.ToString());
        Assert.ThrowsException<ArgumentException>(() => new OperationDefinitionId(" "));
    }

    /// <summary>
    /// Verifies that a custom identifier factory changes persistence conversion without replacing the entity.
    /// </summary>
    [TestMethod]
    public void CustomIdentifierStrategyChangesTheSharedEntityMapping()
    {
        var defaultOptions = new AxolotlEntityFrameworkStorageOptions();
        var customOptions = new AxolotlEntityFrameworkStorageOptions()
            .UseIdFactory<GuidTextOperationDefinitionIdFactory>();
        var dbOptions = new DbContextOptionsBuilder<AxolotlDbContext>()
            .UseSqlite("Data Source=:memory:")
            .Options;

        using var defaultContext = new AxolotlDbContext(dbOptions, defaultOptions);
        using var customContext = new AxolotlDbContext(dbOptions, customOptions);
        var defaultConverter = defaultContext.Model
            .FindEntityType(typeof(OperationDefinitionEntity))!
            .FindProperty(nameof(OperationDefinitionEntity.Id))!
            .GetValueConverter()!;
        var customConverter = customContext.Model
            .FindEntityType(typeof(OperationDefinitionEntity))!
            .FindProperty(nameof(OperationDefinitionEntity.Id))!
            .GetValueConverter()!;

        Assert.AreEqual(typeof(byte[]), defaultConverter.ProviderClrType);
        Assert.AreEqual(typeof(string), customConverter.ProviderClrType);
        Assert.IsInstanceOfType<OperationDefinitionEntity>(new OperationDefinitionEntity
        {
            Id = customOptions.IdFactory.Create(),
            DefinitionKey = "operations.custom",
            Format = OperationDefinitionFormat.Yaml,
            Content = "key: operations.custom",
            MetadataJson = "{}"
        });
    }

    /// <summary>
    /// Verifies that registration requires a host context and enforces the single-storage rule in both directions.
    /// </summary>
    [TestMethod]
    public void RegistrationRequiresAHostContextAndAllowsOnlyOneStorage()
    {
        IServiceCollection unconfiguredServices = new ServiceCollection();
        var unconfiguredBuilder = unconfiguredServices.AddAxolotl();
        Assert.ThrowsException<InvalidOperationException>(() =>
            unconfiguredBuilder.UseEntityFrameworkStorage<TestHostDbContext>());

        IServiceCollection fileFirstServices = new ServiceCollection();
        fileFirstServices.AddDbContext<TestHostDbContext>(options => options.UseSqlite("Data Source=file-first.db"));
        var fileFirstBuilder = fileFirstServices
            .AddAxolotl()
            .UseFileSystemStorage(storage => storage.InDirectory(Path.GetTempPath()));
        Assert.ThrowsException<InvalidOperationException>(() =>
            fileFirstBuilder.UseEntityFrameworkStorage<TestHostDbContext>());
    }

    /// <summary>
    /// Verifies options guards and the concrete context constructor guard.
    /// </summary>
    [TestMethod]
    public void StorageOptionsAndContextGuardInvalidConfiguration()
    {
        var storageOptions = new AxolotlEntityFrameworkStorageOptions();
        var contextOptions = new DbContextOptionsBuilder<AxolotlDbContext>()
            .UseSqlite("Data Source=guards.db")
            .Options;

        Assert.ThrowsException<ArgumentNullException>(() => storageOptions.Entity(null!));
        Assert.ThrowsException<ArgumentNullException>(() => storageOptions.UseIdFactory(null!));
        Assert.ThrowsException<ArgumentNullException>(() => new AxolotlDbContext(contextOptions, null!));
    }

    /// <summary>
    /// Verifies internal context infrastructure guards invalid dependencies and rejects non-Axolotl contexts.
    /// </summary>
    [TestMethod]
    public void InternalContextInfrastructureGuardsInvalidDependencies()
    {
        var storageOptions = new AxolotlEntityFrameworkStorageOptions();
        var hostOptions = new DbContextOptionsBuilder<TestHostDbContext>()
            .UseSqlite("Data Source=internal-guards.db")
            .Options;
        var axolotlOptions = new DbContextOptionsBuilder<AxolotlDbContext>()
            .UseSqlite("Data Source=internal-guards.db")
            .Options;
        IServiceCollection services = new ServiceCollection();
        using var provider = services.BuildServiceProvider();
        var scopeFactory = provider.GetRequiredService<IServiceScopeFactory>();

        Assert.ThrowsException<ArgumentNullException>(() =>
            new AxolotlDbContextFactory<TestHostDbContext>(null!, storageOptions));
        Assert.ThrowsException<ArgumentNullException>(() =>
            new AxolotlDbContextFactory<TestHostDbContext>(scopeFactory, null!));

        using var hostContext = new TestHostDbContext(hostOptions);
        using var axolotlContext = new AxolotlDbContext(axolotlOptions, storageOptions);
        var cacheKeyFactory = new AxolotlModelCacheKeyFactory();

        Assert.ThrowsException<InvalidOperationException>(() => cacheKeyFactory.Create(hostContext, designTime: false));
        Assert.IsNotNull(cacheKeyFactory.Create(axolotlContext, designTime: true));
    }

    /// <summary>
    /// Supplies a normal host context without Axolotl inheritance or entity declarations.
    /// </summary>
    private sealed class TestHostDbContext : DbContext
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="TestHostDbContext"/> class.
        /// </summary>
        /// <param name="options">The host database options.</param>
        public TestHostDbContext(DbContextOptions<TestHostDbContext> options)
            : base(options)
        {
        }
    }

    /// <summary>
    /// Persists opaque identifiers as canonical GUID text for test purposes.
    /// </summary>
    public sealed class GuidTextOperationDefinitionIdFactory : IOperationDefinitionIdFactory
    {
        /// <inheritdoc />
        public OperationDefinitionId Create() => new(Guid.NewGuid().ToString("N"));

        /// <inheritdoc />
        public ValueConverter CreateConverter()
        {
            return new ValueConverter<OperationDefinitionId, string>(
                identifier => identifier.Value,
                value => new OperationDefinitionId(value));
        }
    }
}
