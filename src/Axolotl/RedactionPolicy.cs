namespace Axolotl.Mesh;

public sealed record RedactionPolicy
{
    public string[] Headers { get; init; } = [];

    public string[] BodyPaths { get; init; } = [];
}
