using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Axolotl.Mesh.Storage.EntityFrameworkCore;

/// <summary>
/// Stores raw operation definitions through the Axolotl Entity Framework Core context.
/// </summary>
public sealed class EntityFrameworkOperationDefinitionStore : IOperationDefinitionStore
{
    private readonly IDbContextFactory<AxolotlDbContext> dbContextFactory;
    private readonly AxolotlEntityFrameworkStorageOptions storageOptions;

    /// <summary>
    /// Initializes a new instance of the <see cref="EntityFrameworkOperationDefinitionStore"/> class.
    /// </summary>
    /// <param name="dbContextFactory">The factory used to create short-lived Axolotl database contexts.</param>
    /// <param name="storageOptions">The configured Axolotl storage options.</param>
    public EntityFrameworkOperationDefinitionStore(
        IDbContextFactory<AxolotlDbContext> dbContextFactory,
        AxolotlEntityFrameworkStorageOptions storageOptions)
    {
        this.dbContextFactory = dbContextFactory ?? throw new ArgumentNullException(nameof(dbContextFactory));
        this.storageOptions = storageOptions ?? throw new ArgumentNullException(nameof(storageOptions));
    }

    /// <inheritdoc />
    public IAsyncEnumerable<StoredOperationDefinition> ReadAsync(
        OperationDefinitionFilter? filter = null,
        CancellationToken cancellationToken = default)
    {
        return EnumerateAsync(LoadDefinitionsAsync(filter, cancellationToken));
    }

    /// <inheritdoc />
    public async ValueTask<StoredOperationDefinition> UpsertAsync(
        OperationDefinitionWriteRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Id);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Format);

        await using var dbContext = await dbContextFactory
            .CreateDbContextAsync(cancellationToken)
            .ConfigureAwait(false);
        var existing = await dbContext.OperationDefinitions
            .SingleOrDefaultAsync(definition => definition.DefinitionKey == request.Id, cancellationToken)
            .ConfigureAwait(false);
        var now = DateTimeOffset.UtcNow;

        if (existing is null)
        {
            existing = new OperationDefinitionEntity
            {
                Id = storageOptions.IdFactory.Create(),
                DefinitionKey = request.Id,
                Format = request.Format,
                Content = request.Content,
                Revision = 1,
                UpdatedAtUtc = now,
                MetadataJson = SerializeMetadata(request.Metadata)
            };
            dbContext.OperationDefinitions.Add(existing);
        }
        else
        {
            existing.Format = request.Format;
            existing.Content = request.Content;
            existing.Revision++;
            existing.UpdatedAtUtc = now;
            existing.MetadataJson = SerializeMetadata(request.Metadata);
        }

        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ToStoredDefinition(existing);
    }

    /// <inheritdoc />
    public async ValueTask<bool> DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        await using var dbContext = await dbContextFactory
            .CreateDbContextAsync(cancellationToken)
            .ConfigureAwait(false);
        var existing = await dbContext.OperationDefinitions
            .SingleOrDefaultAsync(definition => definition.DefinitionKey == id, cancellationToken)
            .ConfigureAwait(false);
        if (existing is null)
        {
            return false;
        }

        dbContext.OperationDefinitions.Remove(existing);
        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    private async Task<StoredOperationDefinition[]> LoadDefinitionsAsync(
        OperationDefinitionFilter? filter,
        CancellationToken cancellationToken)
    {
        await using var dbContext = await dbContextFactory
            .CreateDbContextAsync(cancellationToken)
            .ConfigureAwait(false);
        IQueryable<OperationDefinitionEntity> query = dbContext.OperationDefinitions.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(filter?.OperationKey))
        {
            query = query.Where(definition => definition.DefinitionKey == filter.OperationKey);
        }

        var definitions = await query
            .OrderBy(definition => definition.DefinitionKey)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return [.. definitions.Select(ToStoredDefinition)];
    }

    private static async IAsyncEnumerable<StoredOperationDefinition> EnumerateAsync(
        Task<StoredOperationDefinition[]> definitionsTask)
    {
        foreach (var definition in await definitionsTask.ConfigureAwait(false))
        {
            yield return definition;
        }
    }

    private static StoredOperationDefinition ToStoredDefinition(OperationDefinitionEntity entity)
    {
        return new StoredOperationDefinition
        {
            Id = entity.DefinitionKey,
            Format = entity.Format,
            Content = entity.Content,
            Revision = entity.Revision,
            UpdatedAtUtc = entity.UpdatedAtUtc,
            Metadata = DeserializeMetadata(entity.MetadataJson)
        };
    }

    private static string SerializeMetadata(IReadOnlyDictionary<string, string> metadata)
    {
        return JsonSerializer.Serialize(metadata, AxolotlJson.Options);
    }

    private static IReadOnlyDictionary<string, string> DeserializeMetadata(string metadataJson)
    {
        return JsonSerializer.Deserialize<Dictionary<string, string>>(metadataJson, AxolotlJson.Options) ??
            new Dictionary<string, string>();
    }
}
