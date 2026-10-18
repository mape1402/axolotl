using Axolotl.Mesh.Management;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Axolotl.Mesh.WebUI;

/// <summary>
/// Provides endpoint registration helpers for the opt-in Axolotl WebUI.
/// </summary>
public static class AxolotlWebUiEndpointRouteBuilderExtensions
{
    /// <summary>
    /// Maps the Axolotl WebUI and its management API below the supplied route prefix.
    /// </summary>
    /// <param name="endpoints">The application endpoint route builder.</param>
    /// <param name="pattern">The route prefix used to host the WebUI.</param>
    /// <returns>The endpoint route builder.</returns>
    public static IEndpointRouteBuilder MapAxolotlWebUi(
        this IEndpointRouteBuilder endpoints,
        string pattern = "/axolotl")
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        ArgumentException.ThrowIfNullOrWhiteSpace(pattern);

        var group = endpoints.MapGroup(pattern.TrimEnd('/'));
        group.MapGet("/", () => Results.Content(WebUiHtml.Content, "text/html"));
        group.MapGet("/api/definitions", GetDefinitionsAsync);
        group.MapGet("/api/definitions/{**id}", GetDefinitionAsync);
        group.MapPut("/api/definitions/{**id}", SaveDefinitionAsync);
        group.MapDelete("/api/definitions/{**id}", DeleteDefinitionAsync);
        group.MapPost("/api/execute", ExecuteAsync);
        return endpoints;
    }

    private static async Task<IResult> GetDefinitionsAsync(
        IOperationDefinitionManagementService management,
        CancellationToken cancellationToken)
    {
        var definitions = new List<OperationDefinitionSummary>();
        await foreach (var definition in management.ListAsync(cancellationToken).ConfigureAwait(false))
        {
            definitions.Add(definition);
        }

        return Results.Ok(definitions);
    }

    private static async Task<IResult> GetDefinitionAsync(
        string id,
        IOperationDefinitionManagementService management,
        CancellationToken cancellationToken)
    {
        var definition = await management.GetAsync(Uri.UnescapeDataString(id), cancellationToken).ConfigureAwait(false);
        return definition is null ? Results.NotFound() : Results.Ok(definition);
    }

    private static async Task<IResult> SaveDefinitionAsync(
        string id,
        WebUiDefinitionRequest request,
        IOperationDefinitionManagementService management,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var inspection = await management.SaveAsync(new OperationDefinitionWriteRequest
        {
            Id = Uri.UnescapeDataString(id),
            Format = request.Format,
            Content = request.Content,
            Metadata = request.Metadata
        }, cancellationToken).ConfigureAwait(false);
        return Results.Ok(inspection);
    }

    private static async Task<IResult> DeleteDefinitionAsync(
        string id,
        IOperationDefinitionManagementService management,
        CancellationToken cancellationToken)
    {
        var deleted = await management.DeleteAsync(Uri.UnescapeDataString(id), cancellationToken).ConfigureAwait(false);
        return deleted ? Results.NoContent() : Results.NotFound();
    }

    private static async Task<IResult> ExecuteAsync(
        WebUiOperationTestRequest request,
        IAxolotlExecutor executor,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.OperationKey);
        var result = await executor.ExecuteAsync(
                request.OperationKey,
                request.Payload,
                request.Metadata,
                cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(result);
    }
}
