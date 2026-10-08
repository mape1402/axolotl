using Axolotl.Mesh;

namespace Axolotl.Sample.Api;

/// <summary>
/// Creates execution contexts with correlation metadata.
/// </summary>
internal sealed class OperationExecutionContextFactory : IOperationExecutionContextFactory
{
    /// <inheritdoc />
    public OperationExecutionContext Create(string requestedBy)
    {
        return new OperationExecutionContext
        {
            CorrelationId = Guid.NewGuid().ToString("N"),
            Metadata = new Dictionary<string, string>
            {
                ["requestedBy"] = requestedBy
            }
        };
    }
}
