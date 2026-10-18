using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Axolotl.Mesh.Storage.EntityFrameworkCore;

/// <summary>
/// Stores raw operation definitions through Entity Framework Core.
/// </summary>
/// <typeparam name="TDbContext">The application-defined Axolotl database context type.</typeparam>
public sealed class EntityFrameworkOperationDefinitionStore<TDbContext> : IOperationDefinitionStore
    where TDbContext : AxolotlOperationDbContext
{
    private readonly IDbContextFactory<TDbContext> dbContextFactory;

    /// <summary>
    /// Initializes a new instance of the <see cref="EntityFrameworkOperationDefinitionStore{TDbContext}"/> class.
    /// </summary>
    /// <param name="dbContextFactory">The factory used to create short-lived application database contexts.</param>
    public EntityFrameworkOperationDefinitionStore(IDbContextFactory<TDbContext> dbContextFactory)
    {
        this.dbContextFactory = dbContextFactory ?? throw new ArgumentNullException(nameof(dbContextFactory));
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<StoredOperationDefinition> ReadAsync(
        OperationDefinitionFilter? filter = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbContextFactory
            .CreateDbContextAsync(cancellationToken)
            .ConfigureAwait(false);
        var query = dbContext.OperationDefinitions
            .AsNoTracking()
            .OrderBy(definition => definition.Id)
            .AsAsyncEnumerable();

        await foreach (var definition in query.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            yield return ToStoredDefinition(definition);
        }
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
            .SingleOrDefaultAsync(definition => definition.Id == request.Id, cancellationToken)
            .ConfigureAwait(false);
        var now = DateTimeOffset.UtcNow;

        if (existing is null)
        {
            existing = new OperationDefinitionEntity
            {
                Id = request.Id,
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
            .SingleOrDefaultAsync(definition => definition.Id == id, cancellationToken)
            .ConfigureAwait(false);
        if (existing is null)
        {
            return false;
        }

        dbContext.OperationDefinitions.Remove(existing);
        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    private static StoredOperationDefinition ToStoredDefinition(OperationDefinitionEntity entity)
    {
        return new StoredOperationDefinition
        {
            Id = entity.Id,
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
