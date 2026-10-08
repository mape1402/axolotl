using Axolotl.Mesh;

namespace Axolotl.Sample.Api;

/// <summary>
/// Converts operation execution results to HTTP endpoint results.
/// </summary>
internal interface IOperationHttpResultMapper
{
    /// <summary>
    /// Converts an operation execution result to an HTTP result.
    /// </summary>
    /// <param name="result">The operation execution result.</param>
    /// <returns>The HTTP result.</returns>
    IResult ToHttpResult(OperationExecutionResult result);
}
