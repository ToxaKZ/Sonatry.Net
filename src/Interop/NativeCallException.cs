namespace Sonatry.Native;

internal sealed class NativeCallException(string code, string message, Exception? inner = null) : Exception(message, inner)
{
    public string Code { get; } = code;
}
