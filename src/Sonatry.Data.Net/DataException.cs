namespace Sonatry.Data.Net;

public sealed class DataException(string code, string message, Exception? inner = null) : Exception(message, inner)
{
    public string Code { get; } = code;
}
