namespace Axolotl.Mesh;

/// <summary>
/// Marks a model as an Axolotl operation request.
/// </summary>
public interface IAxolotlRequest
{
}

/// <summary>
/// Marks a model as an Axolotl operation request that returns a response model.
/// </summary>
/// <typeparam name="TResponse">The response model type.</typeparam>
public interface IAxolotlRequest<TResponse>
{
}
