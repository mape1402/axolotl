namespace Axolotl.Mesh;

/// <summary>
/// Defines the contract for turning editable operation versions into immutable compiled operations.
/// </summary>
public interface IOperationCompiler
{
    /// <summary>
    /// Compiles an operation version into a compiled operation.
    /// </summary>
    /// <param name="version">The operation version to compile.</param>
    /// <returns>The compilation result.</returns>
    OperationCompileResult Compile(OperationVersion version);
}
