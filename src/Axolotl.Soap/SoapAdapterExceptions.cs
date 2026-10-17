namespace Axolotl.Mesh.Soap;

internal sealed class SoapConfigurationException : Exception
{
    public SoapConfigurationException(string message)
        : base(message)
    {
    }
}

internal sealed class SoapBodySizeLimitExceededException : Exception
{
    public SoapBodySizeLimitExceededException(OperationErrorCode code, string message)
        : base(message)
    {
        Code = code;
    }

    public OperationErrorCode Code { get; }
}
