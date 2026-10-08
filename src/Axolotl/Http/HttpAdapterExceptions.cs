namespace Axolotl.Mesh.Http;

internal sealed class HttpTemplateException : Exception
{
    public HttpTemplateException(string message)
        : base(message)
    {
    }
}

internal sealed class HttpConfigurationException : Exception
{
    public HttpConfigurationException(string message)
        : base(message)
    {
    }
}

internal sealed class HttpBodySizeLimitExceededException : Exception
{
    public HttpBodySizeLimitExceededException(OperationErrorCode code, string message)
        : base(message)
    {
        Code = code;
    }

    public OperationErrorCode Code { get; }
}
