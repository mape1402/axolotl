using System.Text.Json;
using Axolotl.Mesh;
using Microsoft.Extensions.DependencyInjection;
using OctoMap;

namespace Axolotl.Mesh.OctoMap;

/// <summary>
/// Maps code-first operation models through named OctoMap registrations.
/// </summary>
public sealed class OctoMapOperationPayloadMapper : IOperationPayloadMapper
{
    private readonly IReadOnlyDictionary<string, IOctoMapOperationMapping> mappings;
    private readonly IServiceScopeFactory scopeFactory;

    /// <summary>
    /// Initializes a new instance of the <see cref="OctoMapOperationPayloadMapper"/> class.
    /// </summary>
    /// <param name="mappings">The typed operation mapping registrations.</param>
    /// <param name="scopeFactory">The service scope factory used to resolve the scoped OctoMap mapper.</param>
    public OctoMapOperationPayloadMapper(
        IEnumerable<IOctoMapOperationMapping> mappings,
        IServiceScopeFactory scopeFactory)
    {
        ArgumentNullException.ThrowIfNull(mappings);
        this.mappings = mappings.ToDictionary(mapping => mapping.Id, StringComparer.Ordinal);
        this.scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
    }

    /// <inheritdoc />
    public string Provider => "octomap";

    /// <inheritdoc />
    public ValueTask<OperationMappingResult> MapAsync(
        OperationMappingRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        var mappingId = request.Mapping?.Id;
        if (string.IsNullOrWhiteSpace(mappingId) || !mappings.TryGetValue(mappingId, out var mapping))
        {
            return ValueTask.FromResult(Failure("No matching OctoMap operation mapping is registered."));
        }

        var source = request.SourceModel;
        if (source is null)
        {
            return ValueTask.FromResult(Failure("An OctoMap operation mapping requires a typed source model."));
        }

        try
        {
            using var scope = scopeFactory.CreateScope();
            var output = mapping.Map(scope.ServiceProvider.GetRequiredService<IOctoMapper>(), source);
            return ValueTask.FromResult(OperationMappingResult.Success(
                JsonSerializer.SerializeToNode(output, AxolotlJson.Options)));
        }
        catch (Exception exception) when (exception is InvalidCastException or InvalidOperationException)
        {
            return ValueTask.FromResult(Failure(exception.Message));
        }
    }

    private static OperationMappingResult Failure(string message)
    {
        return OperationMappingResult.Failure(new OperationError
        {
            Code = OperationErrorCode.MappingFailed,
            Message = message
        });
    }
}
