namespace Axolotl.Mesh;

/// <summary>
/// Dispatches operation payload validation to registered validation providers.
/// </summary>
public sealed class OperationPayloadValidatorRegistry : IOperationPayloadValidatorResolver
{
    private readonly IReadOnlyDictionary<string, IOperationPayloadValidator> validators;

    /// <summary>
    /// Initializes a new instance of the <see cref="OperationPayloadValidatorRegistry"/> class.
    /// </summary>
    /// <param name="validators">The registered validation providers.</param>
    public OperationPayloadValidatorRegistry(IEnumerable<IOperationPayloadValidator> validators)
    {
        ArgumentNullException.ThrowIfNull(validators);
        this.validators = validators.ToDictionary(validator => validator.Provider, StringComparer.OrdinalIgnoreCase);
    }

    /// <inheritdoc />
    public async ValueTask<OperationValidationResult> ValidateAsync(
        OperationValidationRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var validationGroups = request.Validations.Length == 0
            ? [new KeyValuePair<string, OperationValidationReference[]>("default", [])]
            : request.Validations
                .GroupBy(validation => validation.Provider, StringComparer.OrdinalIgnoreCase)
                .Select(group => new KeyValuePair<string, OperationValidationReference[]>(group.Key, [.. group]))
                .ToArray();
        var errors = new List<OperationError>();

        foreach (var group in validationGroups)
        {
            if (!validators.TryGetValue(group.Key, out var validator))
            {
                errors.Add(new OperationError
                {
                    Code = OperationErrorCode.ValidationFailed,
                    Message = $"No validation provider is registered for '{group.Key}'."
                });
                continue;
            }

            var result = await validator.ValidateAsync(request with { Validations = group.Value }, cancellationToken)
                .ConfigureAwait(false);
            errors.AddRange(result.Errors);
        }

        return errors.Count == 0
            ? OperationValidationResult.Success
            : OperationValidationResult.Failure([.. errors]);
    }
}
