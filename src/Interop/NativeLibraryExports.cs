using System.Reflection;
using System.Runtime.InteropServices;

namespace Sonatry.Native;

internal sealed class NativeLibraryExports
{
    internal nint Handle { get; }
    internal NativeJsonCall Invoke { get; }
    internal NativeBufferFree Free { get; }

    internal NativeLibraryExports(string component, string? path)
    {
        var prefix = "sonatry_" + component;
        try
        {
            Handle = path is null
                ? NativeLibrary.Load(prefix, Assembly.GetExecutingAssembly(), DllImportSearchPath.SafeDirectories)
                : NativeLibrary.Load(path);
            var version = Marshal.GetDelegateForFunctionPointer<NativeAbiVersion>(NativeLibrary.GetExport(Handle, prefix + "_abi_version"));
            if (version() != 1)
                throw new NativeCallException("incompatible_abi", "This SDK requires native Sonatry ABI 1.");
            Invoke = Marshal.GetDelegateForFunctionPointer<NativeJsonCall>(NativeLibrary.GetExport(Handle, prefix + "_call"));
            Free = Marshal.GetDelegateForFunctionPointer<NativeBufferFree>(NativeLibrary.GetExport(Handle, prefix + "_free"));
        }
        catch (Exception error)
        {
            if (Handle != nint.Zero) NativeLibrary.Free(Handle);
            if (error is NativeCallException) throw;
            throw new NativeCallException("native_library_unavailable", "Cannot load the matching Sonatry " + component + " library.", error);
        }
    }
}
