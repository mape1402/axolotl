using System.Reflection;

namespace Axolotl.Mesh.DependencyInjection;

/// <summary>
/// Default implementation of <see cref="IAxolotlRequestsBuilder"/>.
/// </summary>
public sealed class AxolotlRequestsBuilder : IAxolotlRequestsBuilder
{
    private readonly AxolotlRequestRegistryOptions options;

    /// <summary>
    /// Initializes a new instance of the <see cref="AxolotlRequestsBuilder"/> class.
    /// </summary>
    /// <param name="options">The operation provider options being configured.</param>
    public AxolotlRequestsBuilder(AxolotlRequestRegistryOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        this.options = options;
    }

    /// <inheritdoc />
    public IAxolotlRequestsBuilder FromAssembly(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);

        if (!options.Assemblies.Contains(assembly))
        {
            options.Assemblies.Add(assembly);
        }

        return this;
    }

    /// <inheritdoc />
    public IAxolotlRequestsBuilder FromAssemblyContaining<T>()
    {
        return FromAssembly(typeof(T).Assembly);
    }
}
