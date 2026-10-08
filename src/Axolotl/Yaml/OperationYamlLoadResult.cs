namespace Axolotl.Mesh.Yaml;

/// <summary>
/// Represents the result of loading an operation version from YAML.
/// </summary>
public sealed record OperationYamlLoadResult
{
    /// <summary>
    /// Gets a value indicating whether loading succeeded.
    /// </summary>
    public bool Succeeded => Errors.Length == 0;

    /// <summary>
    /// Gets the loaded operation version.
    /// </summary>
    public OperationVersion? OperationVersion { get; init; }

    /// <summary>
    /// Gets YAML load errors.
    /// </summary>
    public OperationError[] Errors { get; init; } = [];

    /// <summary>
    /// Creates a successful YAML load result.
    /// </summary>
    /// <param name="operationVersion">The loaded operation version.</param>
    /// <returns>The successful YAML load result.</returns>
    public static OperationYamlLoadResult Success(OperationVersion operationVersion)
    {
        ArgumentNullException.ThrowIfNull(operationVersion);

        return new OperationYamlLoadResult
        {
            OperationVersion = operationVersion
        };
    }

    /// <summary>
    /// Creates a failed YAML load result.
    /// </summary>
    /// <param name="errors">The YAML load errors.</param>
    /// <returns>The failed YAML load result.</returns>
    public static OperationYamlLoadResult Failure(params OperationError[] errors)
    {
        return new OperationYamlLoadResult
        {
            Errors = errors
        };
    }
}
