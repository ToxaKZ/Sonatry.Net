using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Runtime.InteropServices;

namespace Sonatry.Native;

internal sealed class NativeLibraryClient : IDisposable
{
    // shortcut: keep runtimes mapped for process lifetime; require an unload contract before unloading native workers.
    private static readonly ConcurrentDictionary<string, Lazy<NativeLibraryExports>> Libraries = new(StringComparer.Ordinal);
    private readonly NativeLibraryExports library;
    private int disposed;

    internal NativeLibraryClient(string component, string? path)
    {
        var selected = path ?? Environment.GetEnvironmentVariable("SONATRY_" + component.ToUpperInvariant() + "_LIBRARY");
        var fullPath = string.IsNullOrWhiteSpace(selected) ? null : Path.GetFullPath(selected);
        var key = fullPath ?? "sonatry_" + component;
        try { library = Libraries.GetOrAdd(key, _ => new(() => new(component, fullPath))).Value; }
        catch { Libraries.TryRemove(key, out _); throw; }
    }

    internal JsonElement Call(string operation, JsonObject parameters)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        parameters["op"] = operation;
        return ReadResponse(library.Invoke(parameters.ToJsonString(NativeJson.Options)));
    }

    internal JsonElement CallExport(string name, Func<nint, nint> invoke)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        return ReadResponse(invoke(NativeLibrary.GetExport(library.Handle, name)));
    }

    private JsonElement ReadResponse(nint pointer)
    {
        if (pointer == nint.Zero)
            throw new NativeCallException("invalid_native_response", "The native library returned a null response.");
        try
        {
            var json = Marshal.PtrToStringUTF8(pointer)
                ?? throw new NativeCallException("invalid_native_response", "The native response is not UTF-8 text.");
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (!root.GetProperty("ok").GetBoolean())
            {
                var error = root.GetProperty("error");
                throw new NativeCallException(error.GetProperty("code").GetString() ?? "native_error",
                    error.GetProperty("message").GetString() ?? "Native operation failed.");
            }
            return root.GetProperty("data").Clone();
        }
        catch (Exception error) when (error is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new NativeCallException("invalid_native_response", "The native library returned an invalid JSON response.", error);
        }
        finally { library.Free(pointer); }
    }

    public void Dispose() => Interlocked.Exchange(ref disposed, 1);
}
