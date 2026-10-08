namespace Axolotl.Mesh;

public interface IAxolotlOperationAdapter
{
    string Kind { get; }

    ValueTask<AdapterValidationResult> ValidateAsync(
        CompiledOperation operation,
        CancellationToken cancellationToken);

    ValueTask<AdapterExecutionResult> ExecuteAsync(
        AdapterExecutionRequest request,
        CancellationToken cancellationToken);
}
