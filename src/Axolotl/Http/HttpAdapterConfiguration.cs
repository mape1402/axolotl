using System.Text.Json;
using System.Text.Json.Nodes;

namespace Axolotl.Mesh.Http;

public sealed record HttpAdapterConfiguration
{
    public const string AdapterKind = "http";

    public string Kind { get; init; } = AdapterKind;

    public required string Method { get; init; }

    public required string BaseUrl { get; init; }

    public required string Path { get; init; }

    public Dictionary<string, string> Query { get; init; } = [];

    public Dictionary<string, string> Headers { get; init; } = [];

    public JsonNode? BodyTemplate { get; init; }

    public int[] ExpectedStatusCodes { get; init; } = [];

    public HttpAuthConfiguration? Auth { get; init; }

    public long? RequestBodySizeLimitBytes { get; init; }

    public long? ResponseBodySizeLimitBytes { get; init; }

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

public sealed record HttpAuthConfiguration
{
    public HttpAuthMode Mode { get; init; } = HttpAuthMode.None;

    public SecretReference? Token { get; init; }

    public SecretReference? Username { get; init; }

    public SecretReference? Password { get; init; }

    public string? HeaderName { get; init; }

    public string? QueryName { get; init; }
}

public enum HttpAuthMode
{
    None,
    Bearer,
    Basic,
    ApiKeyHeader,
    ApiKeyQuery
}
