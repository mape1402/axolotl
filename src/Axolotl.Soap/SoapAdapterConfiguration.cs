using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Axolotl.Mesh.Soap;

/// <summary>
/// Describes SOAP-specific adapter configuration.
/// </summary>
public sealed record SoapAdapterConfiguration
{
    /// <summary>
    /// Defines the adapter kind used for SOAP operations.
    /// </summary>
    public const string AdapterKind = "soap";

    /// <summary>
    /// Gets the adapter kind.
    /// </summary>
    public string Kind { get; init; } = AdapterKind;

    /// <summary>
    /// Gets the SOAP protocol version. Supported values are <c>1.1</c> and <c>1.2</c>.
    /// </summary>
    public string Version { get; init; } = SoapProtocolVersions.Soap11;

    /// <summary>
    /// Gets the SOAP endpoint template.
    /// </summary>
    public required string Endpoint { get; init; }

    /// <summary>
    /// Gets the optional SOAP action template.
    /// </summary>
    public string? Action { get; init; }

    /// <summary>
    /// Gets namespace declarations used by the generated SOAP envelope.
    /// </summary>
    public Dictionary<string, string> Namespaces { get; init; } = [];

    /// <summary>
    /// Gets additional HTTP header templates.
    /// </summary>
    public Dictionary<string, string> Headers { get; init; } = [];

    /// <summary>
    /// Gets the SOAP envelope template.
    /// </summary>
    [JsonPropertyName("envelope")]
    public JsonNode? EnvelopeTemplate { get; init; }

    /// <summary>
    /// Gets expected HTTP status codes.
    /// </summary>
    public int[] ExpectedStatusCodes { get; init; } = [];

    /// <summary>
    /// Gets authentication configuration.
    /// </summary>
    public SoapAuthConfiguration? Auth { get; init; }

    /// <summary>
    /// Gets the optional request body size limit in bytes.
    /// </summary>
    public long? RequestBodySizeLimitBytes { get; init; }

    /// <summary>
    /// Gets the optional response body size limit in bytes.
    /// </summary>
    public long? ResponseBodySizeLimitBytes { get; init; }

    /// <summary>
    /// Converts this SOAP configuration into the adapter-neutral configuration shape.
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
/// Lists SOAP protocol version constants.
/// </summary>
public static class SoapProtocolVersions
{
    /// <summary>
    /// SOAP 1.1.
    /// </summary>
    public const string Soap11 = "1.1";

    /// <summary>
    /// SOAP 1.2.
    /// </summary>
    public const string Soap12 = "1.2";
}

/// <summary>
/// Describes SOAP authentication configuration.
/// </summary>
public sealed record SoapAuthConfiguration
{
    /// <summary>
    /// Gets the authentication mode.
    /// </summary>
    public SoapAuthMode Mode { get; init; } = SoapAuthMode.None;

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
}

/// <summary>
/// Lists supported SOAP authentication modes.
/// </summary>
public enum SoapAuthMode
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
    ApiKeyHeader
}
