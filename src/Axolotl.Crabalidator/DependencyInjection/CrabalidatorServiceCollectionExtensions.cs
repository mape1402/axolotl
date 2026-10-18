using Axolotl.Mesh.DependencyInjection;
using Crabalidator.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;

namespace Axolotl.Mesh.Crabalidator.DependencyInjection;

/// <summary>
/// Provides Crabalidator registration helpers for Axolotl.Mesh.
/// </summary>
public static class CrabalidatorServiceCollectionExtensions
{
    /// <summary>
    /// Registers Crabalidator and typed operation validation registrations.
    /// </summary>
    /// <param name="builder">The Axolotl builder.</param>
    /// <param name="configure">The Crabalidator operation validation configuration callback.</param>
    /// <returns>The same builder for chaining.</returns>
    public static IAxolotlBuilder UseCrabalidator(
        this IAxolotlBuilder builder,
        Action<ICrabalidatorOperationValidationBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configure);

        var validationBuilder = new CrabalidatorOperationValidationBuilder();
        configure(validationBuilder);
        builder.Services.AddCrabalidator(registration =>
        {
            foreach (var configureRegistration in validationBuilder.Configuration)
            {
                configureRegistration(registration);
            }
        });
        foreach (var validation in validationBuilder.Validations)
        {
            builder.Services.AddSingleton(validation);
            builder.Services.AddSingleton<ICrabalidatorOperationValidation>(validation);
        }

        return builder.UseValidationProvider<CrabalidatorOperationPayloadValidator>();
    }
}
