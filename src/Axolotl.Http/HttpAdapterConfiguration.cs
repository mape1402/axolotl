using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Axolotl.Mesh.Http;

/// <summary>
/// Describes HTTP-specific adapter configuration.
/// </summary>
public sealed record HttpAdapterConfiguration
{
    /// <summary>
    /// Defines the adapter kind used for HTTP operations.
    /// </summary>
    public const string AdapterKind = "http";

    /// <summary>
    /// Gets the adapter kind.
    /// </summary>
    public string Kind { get; init; } = AdapterKind;

    /// <summary>
    /// Gets the HTTP method.
    /// </summary>
    public required string Method { get; init; }

    /// <summary>
    /// Gets the base URL or secret reference expression.
    /// </summary>
    public required string BaseUrl { get; init; }

    /// <summary>
    /// Gets the request path template.
    /// </summary>
    public required string Path { get; init; }

    /// <summary>
    /// Gets query parameter templates.
    /// </summary>
    public Dictionary<string, string> Query { get; init; } = [];

    /// <summary>
    /// Gets header templates.
    /// </summary>
    public Dictionary<string, string> Headers { get; init; } = [];

    /// <summary>
    /// Gets the optional request body template.
    /// </summary>
    [JsonPropertyName("body")]
    public JsonNode? BodyTemplate { get; init; }

    /// <summary>
    /// Gets expected HTTP status codes.
    /// </summary>
    public int[] ExpectedStatusCodes { get; init; } = [];

    /// <summary>
    /// Gets authentication configuration.
    /// </summary>
    public HttpAuthConfiguration? Auth { get; init; }

    /// <summary>
    /// Gets the optional request body size limit in bytes.
    /// </summary>
    public long? RequestBodySizeLimitBytes { get; init; }

    /// <summary>
    /// Gets the optional response body size limit in bytes.
    /// </summary>
    public long? ResponseBodySizeLimitBytes { get; init; }

    /// <summary>
    /// Converts this HTTP configuration into the adapter-neutral configuration shape.
    /// </summary>
    /// <returns>The adapter configuration.</returns>
    public AdapterConfiguration ToAdapterConfiguration()
    {
        var settings = JsonSerializer.SerializeToNode(this, AxolotlJson.Options)?.AsObject() ?? [];

        return new AdapterConfiguration
        {
            Kind = AdapterKind,
            Settings = settings,
            RequiredCapabilities = [AdapterKind]
        };
    }
}

/// <summary>
/// Describes HTTP authentication configuration.
/// </summary>
public sealed record HttpAuthConfiguration
{
    /// <summary>
    /// Gets the authentication mode.
    /// </summary>
    public HttpAuthMode Mode { get; init; } = HttpAuthMode.None;

    /// <summary>
    /// Gets the token reference for bearer or API key authentication.
    /// </summary>
    public SecretReference? Token { get; init; }

    /// <summary>
    /// Gets the username reference for basic authentication.
    /// </summary>
    public SecretReference? Username { get; init; }

    /// <summary>
    /// Gets the password reference for basic authentication.
    /// </summary>
    public SecretReference? Password { get; init; }

    /// <summary>
    /// Gets the header name used for API key authentication.
    /// </summary>
    public string? HeaderName { get; init; }

    /// <summary>
    /// Gets the query parameter name used for API key authentication.
    /// </summary>
    public string? QueryName { get; init; }
}

/// <summary>
/// Lists supported HTTP authentication modes.
/// </summary>
public enum HttpAuthMode
{
    /// <summary>
    /// No authentication is applied.
    /// </summary>
    None,

    /// <summary>
    /// Bearer token authentication is applied.
    /// </summary>
    Bearer,

    /// <summary>
    /// Basic authentication is applied.
    /// </summary>
    Basic,

    /// <summary>
    /// API key authentication is applied with a header.
    /// </summary>
    ApiKeyHeader,

    /// <summary>
    /// API key authentication is applied with a query parameter.
    /// </summary>
    ApiKeyQuery
}
