using System.Text.Json.Nodes;
using Axolotl.Mesh;
using ButterMorph.Abstractions;
using ButterMorph.Core;
using ButterMorph.Json;

namespace Axolotl.Mesh.ButterMorph;

/// <summary>
/// Validates JSON payloads with ButterMorph validation documents.
/// </summary>
public sealed class ButterMorphOperationPayloadValidator : IOperationPayloadValidator
{
    private readonly IButterMorphEngine engine;
    private readonly IDslParser parser;
    private readonly JsonReader reader = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="ButterMorphOperationPayloadValidator"/> class.
    /// </summary>
    /// <param name="engine">The ButterMorph engine.</param>
    /// <param name="parser">The ButterMorph DSL parser.</param>
    public ButterMorphOperationPayloadValidator(IButterMorphEngine engine, IDslParser parser)
    {
        this.engine = engine ?? throw new ArgumentNullException(nameof(engine));
        this.parser = parser ?? throw new ArgumentNullException(nameof(parser));
    }

    /// <inheritdoc />
    public string Provider => "buttermorph";

    /// <inheritdoc />
    public ValueTask<OperationValidationResult> ValidateAsync(
        OperationValidationRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        var errors = new List<OperationError>();
        foreach (var reference in request.Validations)
        {
            if (!TryGetDsl(reference, out var dsl))
            {
                errors.Add(CreateError("A ButterMorph validation requires a 'dsl' snapshot property."));
                continue;
            }

            try
            {
                var document = parser.Parse(new DslDefinition { Content = dsl });
                if (document is not IValidationDocument validation)
                {
                    errors.Add(CreateError("The ButterMorph DSL document is not a validation document."));
                    continue;
                }

                var alias = ResolveSourceAlias(reference);
                var source = reader.Read(new StructureInput
                {
                    Format = "json",
                    Content = request.Payload?.ToJsonString(AxolotlJson.Options) ?? "null"
                });
                var result = engine.Validate(new ValidationRequest
                {
                    SourceGraph = source,
                    PayloadAlias = alias,
                    Sources = new Dictionary<string, IStructureGraph>(StringComparer.Ordinal)
                    {
                        [alias] = source
                    },
                    Definition = validation
                });

                if (!result.IsValid)
                {
                    errors.Add(CreateError(CreateDiagnosticMessage(result.Diagnostics)));
                }
            }
            catch (Exception exception) when (exception is InvalidOperationException or FormatException or System.Text.Json.JsonException)
            {
                errors.Add(CreateError(exception.Message));
            }
        }

        return ValueTask.FromResult(errors.Count == 0
            ? OperationValidationResult.Success
            : OperationValidationResult.Failure([.. errors]));
    }

    private static bool TryGetDsl(OperationValidationReference reference, out string dsl)
    {
        dsl = string.Empty;
        if (reference.Snapshot is null)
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

    private static string ResolveSourceAlias(OperationValidationReference reference)
    {
        if (reference.Snapshot!["sourceAlias"] is JsonValue value &&
            value.TryGetValue<string>(out var alias) &&
            !string.IsNullOrWhiteSpace(alias))
        {
            return alias;
        }

        return "source";
    }

    private static string CreateDiagnosticMessage(IReadOnlyCollection<DiagnosticEntry> diagnostics)
    {
        return diagnostics.FirstOrDefault()?.Message ?? "ButterMorph validation failed.";
    }

    private static OperationError CreateError(string message)
    {
        return new OperationError
        {
            Code = OperationErrorCode.ValidationFailed,
            Message = message
        };
    }
}
