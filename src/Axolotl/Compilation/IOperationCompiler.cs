namespace Axolotl.Mesh;

public interface IOperationCompiler
{
    OperationCompileResult Compile(OperationVersion version);
}
