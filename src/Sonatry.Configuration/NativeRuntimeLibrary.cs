using System.Runtime.InteropServices;

namespace Sonatry.Configuration;

public static class NativeRuntimeLibrary
{
    public static string? FindBundled(string name, string assemblyPath)
    {
        var file = OperatingSystem.IsWindows() ? name + ".dll" : "lib" + name + (OperatingSystem.IsMacOS() ? ".dylib" : ".so");
        foreach (var directory in new[] { AppContext.BaseDirectory, Path.GetDirectoryName(assemblyPath)! }.Distinct(StringComparer.Ordinal))
            foreach (var path in new[] { Path.Combine(directory, file), Path.Combine(directory, "runtimes", RuntimeInformation.RuntimeIdentifier, "native", file) })
                if (File.Exists(path)) return Path.GetFullPath(path);
        return null;
    }
}
