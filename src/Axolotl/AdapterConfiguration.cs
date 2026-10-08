using System.Text.Json.Nodes;

namespace Axolotl.Mesh;

/// <summary>
/// Describes the protocol-specific configuration carried by an operation without binding the core model to a concrete adapter type.
/// </summary>
public sealed record AdapterConfiguration
{
    /// <summary>
    /// Gets the adapter kind that owns this configuration, such as <c>http</c>.
    /// </summary>
    public required string Kind { get; init; }

    /// <summary>
    /// Gets the adapter-owned configuration payload.
    /// </summary>
    public JsonObject Settings { get; init; } = [];

    /// <summary>
    /// Gets the adapter capabilities required to execute this adapter configuration.
    /// </summary>
    public string[] RequiredCapabilities { get; init; } = [];
}
