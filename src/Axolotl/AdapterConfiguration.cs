using System.Text.Json.Nodes;

namespace Axolotl.Mesh;

public sealed record AdapterConfiguration
{
    public required string Kind { get; init; }

    public JsonObject Settings { get; init; } = [];

    public string[] RequiredCapabilities { get; init; } = [];
}
