using System.Text.Json.Nodes;
using Axolotl.Mesh;
using ButterMorph.Abstractions;
using ButterMorph.Core;
using ButterMorph.Json;

namespace Axolotl.Mesh.ButterMorph;

/// <summary>
/// Maps JSON payloads with ButterMorph transformation documents.
/// </summary>
public sealed class ButterMorphOperationPayloadMapper : IOperationPayloadMapper
{
    private readonly IButterMorphEngine engine;
    private readonly IDslParser parser;
    private readonly JsonReader reader = new();
    private readonly JsonWriter writer = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="ButterMorphOperationPayloadMapper"/> class.
    /// </summary>
    /// <param name="engine">The ButterMorph engine.</param>
    /// <param name="parser">The ButterMorph DSL parser.</param>
    public ButterMorphOperationPayloadMapper(IButterMorphEngine engine, IDslParser parser)
    {
        this.engine = engine ?? throw new ArgumentNullException(nameof(engine));
        this.parser = parser ?? throw new ArgumentNullException(nameof(parser));
    }

    /// <inheritdoc />
    public string Provider => "buttermorph";

    /// <inheritdoc />
    public ValueTask<OperationMappingResult> MapAsync(
        OperationMappingRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        if (!TryGetDsl(request.Mapping, out var dsl))
        {
            return ValueTask.FromResult(OperationMappingResult.Failure(CreateError(
                "A ButterMorph mapping requires a 'dsl' snapshot property.")));
        }

        try
        {
            var document = parser.Parse(new DslDefinition { Content = dsl });
            if (document is not ITransformationDocument transformation)
            {
                return ValueTask.FromResult(OperationMappingResult.Failure(CreateError(
                    "The ButterMorph DSL document is not a transformation document.")));
            }

            var sourceAlias = ResolveSourceAlias(request.Mapping!);
            var source = reader.Read(new StructureInput
            {
                Format = "json",
                Content = request.Payload?.ToJsonString(AxolotlJson.Options) ?? "null"
            });
            var result = engine.Transform(new TransformationRequest
            {
                Sources = new Dictionary<string, IStructureGraph>(StringComparer.Ordinal)
                {
                    [sourceAlias] = source
                },
                Definition = transformation
            });

            if (!result.Succeeded || result.ResultGraph is null)
            {
                return ValueTask.FromResult(OperationMappingResult.Failure(CreateError(
                    CreateDiagnosticMessage(result.Diagnostics, "ButterMorph mapping failed."))));
            }

            var output = JsonNode.Parse(writer.Write(result.ResultGraph).Content);
            return ValueTask.FromResult(OperationMappingResult.Success(output));
        }
        catch (Exception exception) when (exception is InvalidOperationException or FormatException or System.Text.Json.JsonException)
        {
            return ValueTask.FromResult(OperationMappingResult.Failure(CreateError(exception.Message)));
        }
    }

    private static bool TryGetDsl(OperationMappingReference? reference, out string dsl)
    {
        dsl = string.Empty;
        if (reference is null || reference.Snapshot is null)
        {
            return false;
        }

        if (reference.Snapshot["dsl"] is not JsonValue value ||
            !value.TryGetValue<string>(out var valueText) ||
            string.IsNullOrWhiteSpace(valueText))
        {
            dsl = string.Empty;
            return false;
        }

        dsl = valueText;
        return true;
    }

    private static string ResolveSourceAlias(OperationMappingReference reference)
    {
        if (reference.Snapshot!["sourceAlias"] is JsonValue value &&
            value.TryGetValue<string>(out var alias) &&
            !string.IsNullOrWhiteSpace(alias))
        {
            return alias;
        }

        return "source";
    }

    private static string CreateDiagnosticMessage(
        IReadOnlyCollection<DiagnosticEntry> diagnostics,
        string fallback)
    {
        return diagnostics.FirstOrDefault()?.Message ?? fallback;
    }

    private static OperationError CreateError(string message)
    {
        return new OperationError
        {
            Code = OperationErrorCode.MappingFailed,
            Message = message
        };
    }
}
