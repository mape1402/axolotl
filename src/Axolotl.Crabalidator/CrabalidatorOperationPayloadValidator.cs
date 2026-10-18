using Axolotl.Mesh;
using Crabalidator;
using Microsoft.Extensions.DependencyInjection;

namespace Axolotl.Mesh.Crabalidator;

/// <summary>
/// Validates code-first operation models through named Crabalidator registrations.
/// </summary>
public sealed class CrabalidatorOperationPayloadValidator : IOperationPayloadValidator
{
    private readonly IReadOnlyDictionary<string, ICrabalidatorOperationValidation> validations;
    private readonly IServiceScopeFactory scopeFactory;

    /// <summary>
    /// Initializes a new instance of the <see cref="CrabalidatorOperationPayloadValidator"/> class.
    /// </summary>
    /// <param name="validations">The typed operation validation registrations.</param>
    /// <param name="scopeFactory">The service scope factory used to resolve Crabalidator.</param>
    public CrabalidatorOperationPayloadValidator(
        IEnumerable<ICrabalidatorOperationValidation> validations,
        IServiceScopeFactory scopeFactory)
    {
        ArgumentNullException.ThrowIfNull(validations);
        this.validations = validations.ToDictionary(validation => validation.Id, StringComparer.Ordinal);
        this.scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
    }

    /// <inheritdoc />
    public string Provider => "crabalidator";

    /// <inheritdoc />
    public async ValueTask<OperationValidationResult> ValidateAsync(
        OperationValidationRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        if (request.SourceModel is null)
        {
            return Failure("A Crabalidator operation validation requires a typed source model.");
        }

        var errors = new List<OperationError>();
        using var scope = scopeFactory.CreateScope();
        var validator = scope.ServiceProvider.GetRequiredService<ICrabalidator>();

        foreach (var reference in request.Validations)
        {
            if (!validations.TryGetValue(reference.Id, out var validation))
            {
                errors.Add(CreateError("No matching Crabalidator operation validation is registered."));
                continue;
            }

            try
            {
                var result = await validation.ValidateAsync(validator, request.SourceModel, cancellationToken)
                    .ConfigureAwait(false);
                errors.AddRange(result.Errors.Select(failure => CreateError(failure.ErrorMessage)));
            }
            catch (InvalidCastException exception)
            {
                errors.Add(CreateError(exception.Message));
            }
        }

        return errors.Count == 0
            ? OperationValidationResult.Success
            : OperationValidationResult.Failure([.. errors]);
    }

    private static OperationValidationResult Failure(string message)
    {
        return OperationValidationResult.Failure(CreateError(message));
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
