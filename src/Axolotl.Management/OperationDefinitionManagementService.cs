using System.Runtime.CompilerServices;

namespace Axolotl.Mesh.Management;

/// <summary>
/// Default implementation of <see cref="IOperationDefinitionManagementService"/>.
/// </summary>
public sealed class OperationDefinitionManagementService : IOperationDefinitionManagementService
{
    private readonly IOperationDefinitionStore store;
    private readonly IOperationDefinitionDecoderResolver decoderResolver;
    private readonly IOperationCompiler compiler;
    private readonly IOperationResolver operationResolver;

    /// <summary>
    /// Initializes a new instance of the <see cref="OperationDefinitionManagementService"/> class.
    /// </summary>
    /// <param name="store">The raw operation definition store.</param>
    /// <param name="decoderResolver">The definition decoder resolver.</param>
    /// <param name="compiler">The operation compiler.</param>
    /// <param name="operationResolver">The runtime operation resolver.</param>
    public OperationDefinitionManagementService(
        IOperationDefinitionStore store,
        IOperationDefinitionDecoderResolver decoderResolver,
        IOperationCompiler compiler,
        IOperationResolver operationResolver)
    {
        this.store = store ?? throw new ArgumentNullException(nameof(store));
        this.decoderResolver = decoderResolver ?? throw new ArgumentNullException(nameof(decoderResolver));
        this.compiler = compiler ?? throw new ArgumentNullException(nameof(compiler));
        this.operationResolver = operationResolver ?? throw new ArgumentNullException(nameof(operationResolver));
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<OperationDefinitionSummary> ListAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await foreach (var definition in store.ReadAsync(cancellationToken: cancellationToken).ConfigureAwait(false))
        {
            yield return await DescribeAsync(definition, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async ValueTask<OperationDefinitionInspection?> GetAsync(string id, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        await foreach (var definition in store.ReadAsync(cancellationToken: cancellationToken).ConfigureAwait(false))
        {
            if (string.Equals(definition.Id, id, StringComparison.Ordinal))
            {
                return new OperationDefinitionInspection
                {
                    Definition = definition,
                    Summary = await DescribeAsync(definition, cancellationToken).ConfigureAwait(false)
                };
            }
        }

        return null;
    }

    /// <inheritdoc />
    public ValueTask<OperationDefinitionSummary> ValidateAsync(
        OperationDefinitionWriteRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return DescribeAsync(new StoredOperationDefinition
        {
            Id = request.Id,
            Format = request.Format,
            Content = request.Content,
            Metadata = request.Metadata,
            Revision = 0,
            UpdatedAtUtc = DateTimeOffset.UtcNow
        }, cancellationToken);
    }

    /// <inheritdoc />
    public async ValueTask<OperationDefinitionInspection> SaveAsync(
        OperationDefinitionWriteRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var definition = await store.UpsertAsync(request, cancellationToken).ConfigureAwait(false);
        operationResolver.InvalidateAll();
        return new OperationDefinitionInspection
        {
            Definition = definition,
            Summary = await DescribeAsync(definition, cancellationToken).ConfigureAwait(false)
        };
    }

    /// <inheritdoc />
    public async ValueTask<bool> DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        var deleted = await store.DeleteAsync(id, cancellationToken).ConfigureAwait(false);
        if (deleted)
        {
            operationResolver.InvalidateAll();
        }

        return deleted;
    }

    private async ValueTask<OperationDefinitionSummary> DescribeAsync(
        StoredOperationDefinition definition,
        CancellationToken cancellationToken)
    {
        var decoder = decoderResolver.Resolve(definition.Format);
        if (decoder is null)
        {
            return Failure(definition, $"No operation definition decoder is registered for '{definition.Format}'.");
        }

        var decoded = await decoder.DecodeAsync(definition, cancellationToken).ConfigureAwait(false);
        if (!decoded.Succeeded || decoded.OperationVersion is null)
        {
            return new OperationDefinitionSummary
            {
                Id = definition.Id,
                Format = definition.Format,
                IsValid = false,
                Errors = decoded.Errors,
                Revision = definition.Revision,
                UpdatedAtUtc = definition.UpdatedAtUtc
            };
        }

        var compiled = compiler.Compile(decoded.OperationVersion);
        return new OperationDefinitionSummary
        {
            Id = definition.Id,
            Format = definition.Format,
            OperationKey = decoded.OperationVersion.OperationKey,
            Version = decoded.OperationVersion.Version,
            Kind = decoded.OperationVersion.Kind,
            IsValid = compiled.Succeeded,
            Errors = compiled.Errors,
            Revision = definition.Revision,
            UpdatedAtUtc = definition.UpdatedAtUtc
        };
    }

    private static OperationDefinitionSummary Failure(StoredOperationDefinition definition, string message)
    {
        return new OperationDefinitionSummary
        {
            Id = definition.Id,
            Format = definition.Format,
            IsValid = false,
            Errors =
            [
                new OperationError
                {
                    Code = OperationErrorCode.AdapterConfigurationInvalid,
                    Message = message
                }
            ],
            Revision = definition.Revision,
            UpdatedAtUtc = definition.UpdatedAtUtc
        };
    }
}
