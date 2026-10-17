namespace Axolotl.Mesh;

/// <summary>
/// Binds a code-first request model to an Axolotl operation definition.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, AllowMultiple = false, Inherited = false)]
public sealed class AxolotlOperationAttribute : Attribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AxolotlOperationAttribute"/> class.
    /// </summary>
    /// <param name="name">The operation name.</param>
    public AxolotlOperationAttribute(string name)
    {
        Name = string.IsNullOrWhiteSpace(name)
            ? throw new ArgumentException("Operation name is required.", nameof(name))
            : name;
    }

    /// <summary>
    /// Gets the operation name.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the optional operation version.
    /// </summary>
    public string? Version { get; init; }
}
