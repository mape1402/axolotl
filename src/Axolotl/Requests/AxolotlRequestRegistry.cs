using System.Reflection;

namespace Axolotl.Mesh;

/// <summary>
/// Discovers and stores code-first request operation bindings.
/// </summary>
public sealed class AxolotlRequestRegistry : IAxolotlRequestRegistry
{
    /// <summary>
    /// Gets an empty request registry.
    /// </summary>
    public static AxolotlRequestRegistry Empty { get; } = new([]);

    private readonly IReadOnlyDictionary<Type, AxolotlRequestDescriptor> descriptors;

    /// <summary>
    /// Initializes a new instance of the <see cref="AxolotlRequestRegistry"/> class.
    /// </summary>
    /// <param name="assemblies">The assemblies to scan.</param>
    public AxolotlRequestRegistry(IEnumerable<Assembly> assemblies)
    {
        ArgumentNullException.ThrowIfNull(assemblies);

        descriptors = Discover(assemblies).ToDictionary(
            descriptor => descriptor.RequestType,
            descriptor => descriptor);
    }

    /// <inheritdoc />
    public bool TryGet(Type requestType, out AxolotlRequestDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(requestType);

        return descriptors.TryGetValue(requestType, out descriptor!);
    }

    private static IEnumerable<AxolotlRequestDescriptor> Discover(IEnumerable<Assembly> assemblies)
    {
        var seen = new HashSet<Type>();

        foreach (var assembly in assemblies.Where(assembly => assembly is not null).Distinct())
        {
            foreach (var type in assembly.GetTypes())
            {
                if (!seen.Add(type) ||
                    type.IsAbstract ||
                    type.IsInterface ||
                    !IsAxolotlRequest(type))
                {
                    continue;
                }

                var attribute = type.GetCustomAttribute<AxolotlOperationAttribute>(inherit: false);
                if (attribute is null)
                {
                    continue;
                }

                yield return new AxolotlRequestDescriptor
                {
                    RequestType = type,
                    ResponseType = ResolveResponseType(type),
                    OperationName = attribute.Name,
                    Version = attribute.Version
                };
            }
        }
    }

    private static bool IsAxolotlRequest(Type type)
    {
        if (typeof(IAxolotlRequest).IsAssignableFrom(type))
        {
            return true;
        }

        return type
            .GetInterfaces()
            .Any(interfaceType =>
                interfaceType.IsGenericType &&
                interfaceType.GetGenericTypeDefinition() == typeof(IAxolotlRequest<>));
    }

    private static Type? ResolveResponseType(Type requestType)
    {
        var responseTypes = requestType
            .GetInterfaces()
            .Where(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IAxolotlRequest<>))
            .Select(type => type.GetGenericArguments()[0])
            .Distinct()
            .ToArray();

        return responseTypes.Length == 1 ? responseTypes[0] : null;
    }
}
