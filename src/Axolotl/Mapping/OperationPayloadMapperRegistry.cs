using System.Text.Json.Nodes;

namespace Axolotl.Mesh;

/// <summary>
/// Dispatches operation payload mapping to registered mapping providers.
/// </summary>
public sealed class OperationPayloadMapperRegistry : IOperationPayloadMapperResolver
{
    private readonly IReadOnlyDictionary<string, IOperationPayloadMapper> mappers;

    /// <summary>
    /// Initializes a new instance of the <see cref="OperationPayloadMapperRegistry"/> class.
    /// </summary>
    /// <param name="mappers">The registered mapping providers.</param>
    public OperationPayloadMapperRegistry(IEnumerable<IOperationPayloadMapper> mappers)
    {
        ArgumentNullException.ThrowIfNull(mappers);
        this.mappers = mappers.ToDictionary(mapper => mapper.Provider, StringComparer.OrdinalIgnoreCase);
    }

    /// <inheritdoc />
    public ValueTask<OperationMappingResult> MapAsync(
        OperationMappingRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var provider = request.Mapping?.Provider ?? "default";
        if (mappers.TryGetValue(provider, out var mapper))
        {
            return mapper.MapAsync(request, cancellationToken);
        }

        return ValueTask.FromResult(OperationMappingResult.Failure(new OperationError
        {
            Code = OperationErrorCode.MappingFailed,
            Message = $"No mapping provider is registered for '{provider}'."
        }));
    }
}
