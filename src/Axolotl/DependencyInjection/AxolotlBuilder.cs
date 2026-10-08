using Microsoft.Extensions.DependencyInjection;

namespace Axolotl.Mesh.DependencyInjection;

/// <summary>
/// Default implementation of <see cref="IAxolotlBuilder"/>.
/// </summary>
public sealed class AxolotlBuilder : IAxolotlBuilder
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AxolotlBuilder"/> class.
    /// </summary>
    /// <param name="services">The service collection being configured.</param>
    public AxolotlBuilder(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        Services = services;
    }

    /// <inheritdoc />
    public IServiceCollection Services { get; }
}
