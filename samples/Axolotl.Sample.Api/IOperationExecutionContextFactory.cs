using Axolotl.Mesh;

namespace Axolotl.Sample.Api;

/// <summary>
/// Creates execution contexts for sample operation calls.
/// </summary>
internal interface IOperationExecutionContextFactory
{
    /// <summary>
    /// Creates an operation execution context.
    /// </summary>
    /// <param name="requestedBy">The logical caller name.</param>
    /// <returns>The operation execution context.</returns>
    OperationExecutionContext Create(string requestedBy);
}
