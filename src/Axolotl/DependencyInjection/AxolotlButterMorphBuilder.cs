using Microsoft.Extensions.DependencyInjection;

namespace Axolotl.Mesh.DependencyInjection;

/// <summary>
/// Default implementation of <see cref="IAxolotlButterMorphBuilder"/>.
/// </summary>
public sealed class AxolotlButterMorphBuilder : IAxolotlButterMorphBuilder
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AxolotlButterMorphBuilder"/> class.
    /// </summary>
    /// <param name="services">The service collection being configured.</param>
    public AxolotlButterMorphBuilder(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        Services = services;
    }

    /// <inheritdoc />
    public IServiceCollection Services { get; }

    /// <inheritdoc />
    public IAxolotlButterMorphBuilder UseMapper<TMapper>()
        where TMapper : class, IOperationPayloadMapper
    {
        Services.AddSingleton<TMapper>();
        Services.AddSingleton<IOperationPayloadMapper>(serviceProvider =>
            serviceProvider.GetRequiredService<TMapper>());

        return this;
    }

    /// <inheritdoc />
    public IAxolotlButterMorphBuilder UseValidator<TValidator>()
        where TValidator : class, IOperationPayloadValidator
    {
        Services.AddSingleton<TValidator>();
        Services.AddSingleton<IOperationPayloadValidator>(serviceProvider =>
            serviceProvider.GetRequiredService<TValidator>());

        return this;
    }
}
