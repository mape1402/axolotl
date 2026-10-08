using Axolotl.Mesh;

namespace Axolotl.Sample.Api;

/// <summary>
/// Converts Axolotl.Mesh operation results into minimal API results.
/// </summary>
internal sealed class OperationHttpResultMapper : IOperationHttpResultMapper
{
    /// <inheritdoc />
    public IResult ToHttpResult(OperationExecutionResult result)
    {
        if (result.Status == OperationExecutionStatus.Succeeded)
        {
            return Results.Ok(result.Output);
        }

        return Results.Problem(
            result.Error?.Message ?? "Operation execution failed.",
            statusCode: result.Status == OperationExecutionStatus.Cancelled
                ? StatusCodes.Status499ClientClosedRequest
                : StatusCodes.Status502BadGateway,
            extensions: new Dictionary<string, object?>
            {
                ["operationStatus"] = result.Status.ToString(),
                ["errorCode"] = result.Error?.Code.ToString()
            });
    }
}
