using System.Text.Json.Nodes;

namespace Axolotl.Mesh;

/// <summary>
/// Carries the data required to validate an operation payload.
/// </summary>
public sealed record OperationValidationRequest
{
    /// <summary>
    /// Gets the compiled operation being executed.
    /// </summary>
    public required CompiledOperation Operation { get; init; }

    /// <summary>
    /// Gets the per-call execution context.
    /// </summary>
    public OperationExecutionContext Context { get; init; } = new();

    /// <summary>
    /// Gets the validation target.
    /// </summary>
    public required OperationValidationTarget Target { get; init; }

    /// <summary>
    /// Gets validation references associated with the target.
    /// </summary>
    public OperationValidationReference[] Validations { get; init; } = [];

    /// <summary>
    /// Gets the payload to validate.
    /// </summary>
    public JsonNode? Payload { get; init; }

    /// <summary>
    /// Gets the original typed source model when one is available.
    /// </summary>
    public object? SourceModel { get; init; }
}

/// <summary>
/// Lists payload validation targets.
/// </summary>
public enum OperationValidationTarget
{
    /// <summary>
    /// Validates caller input.
    /// </summary>
    Input,

    /// <summary>
    /// Validates normalized operation output.
    /// </summary>
    Output
}
