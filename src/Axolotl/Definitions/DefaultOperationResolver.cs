using System.Collections.Concurrent;

namespace Axolotl.Mesh;

/// <summary>
/// Default operation resolver that composes storage, decoding, compilation, and an in-memory cache.
/// </summary>
public sealed class DefaultOperationResolver : IOperationResolver
{
    private readonly IOperationDefinitionStore store;
    private readonly IOperationDefinitionDecoderResolver decoderResolver;
    private readonly IOperationCompiler compiler;
    private readonly ConcurrentDictionary<string, CompiledOperation?> cache = new(StringComparer.Ordinal);

    /// <summary>
    /// Initializes a new instance of the <see cref="DefaultOperationResolver"/> class.
    /// </summary>
    /// <param name="store">The raw operation definition store.</param>
    /// <param name="decoderResolver">The definition decoder resolver.</param>
    /// <param name="compiler">The operation compiler.</param>
    public DefaultOperationResolver(
        IOperationDefinitionStore store,
        IOperationDefinitionDecoderResolver decoderResolver,
        IOperationCompiler compiler)
    {
        this.store = store ?? throw new ArgumentNullException(nameof(store));
        this.decoderResolver = decoderResolver ?? throw new ArgumentNullException(nameof(decoderResolver));
        this.compiler = compiler ?? throw new ArgumentNullException(nameof(compiler));
    }

    /// <inheritdoc />
    public async ValueTask<CompiledOperation?> ResolveAsync(
        string operationKey,
        string? version = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operationKey);

        var cacheKey = CreateCacheKey(operationKey, version);
        if (cache.TryGetValue(cacheKey, out var cached))
        {
            return cached;
        }

        var resolved = await ResolveUncachedAsync(operationKey, version, cancellationToken).ConfigureAwait(false);
        cache.TryAdd(cacheKey, resolved);
        return resolved;
    }

    /// <inheritdoc />
    public void Invalidate(string operationKey, string? version = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operationKey);
        cache.TryRemove(CreateCacheKey(operationKey, version), out _);
    }

    /// <inheritdoc />
    public void InvalidateAll()
    {
        cache.Clear();
    }

    private async ValueTask<CompiledOperation?> ResolveUncachedAsync(
        string operationKey,
        string? version,
        CancellationToken cancellationToken)
    {
        await foreach (var stored in store.ReadAsync(
                           new OperationDefinitionFilter
                           {
                               OperationKey = operationKey,
                               Version = version
                           },
                           cancellationToken)
                           .ConfigureAwait(false))
        {
            var decoder = decoderResolver.Resolve(stored.Format);
            if (decoder is null)
            {
                continue;
            }

            var decoded = await decoder.DecodeAsync(stored, cancellationToken).ConfigureAwait(false);
            var operationVersion = decoded.OperationVersion;
            if (!decoded.Succeeded || operationVersion is null ||
                !string.Equals(operationVersion.OperationKey, operationKey, StringComparison.Ordinal) ||
                (version is not null && !string.Equals(operationVersion.Version, version, StringComparison.Ordinal)))
            {
                continue;
            }

            var compiled = compiler.Compile(operationVersion);
            if (compiled.Succeeded)
            {
                return compiled.Operation;
            }
        }

        return null;
    }

    private static string CreateCacheKey(string operationKey, string? version)
    {
        return string.Concat(operationKey, "\u001f", version ?? string.Empty);
    }
}
