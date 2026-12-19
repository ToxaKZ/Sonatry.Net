using System.Reflection;
using System.Runtime.Loader;
using Microsoft.Extensions.DependencyInjection;
using Sonatry.Configuration;
using Sonatry.Presentation;

namespace Sonatry.Net.Host;

internal sealed class PluginLoadContext(string entryPath, IReadOnlyList<Assembly> sharedContracts)
    : AssemblyLoadContext(Path.GetFileNameWithoutExtension(entryPath), isCollectible: true)
{
    private static readonly IReadOnlyDictionary<string, Assembly> SharedAssemblies = new[]
    {
        typeof(IPlugin).Assembly,
        typeof(IAudioSource).Assembly,
        typeof(IPanelProvider).Assembly,
        typeof(IServiceCollection).Assembly,
        typeof(ServiceCollectionContainerBuilderExtensions).Assembly
    }.Distinct().ToDictionary(assembly => assembly.GetName().Name!, StringComparer.OrdinalIgnoreCase);

    private readonly IReadOnlyDictionary<string, Assembly> sharedAssemblies = SharedAssemblies.Values.Concat(sharedContracts)
        .Distinct().ToDictionary(assembly => assembly.GetName().Name!, StringComparer.OrdinalIgnoreCase);
    private readonly AssemblyDependencyResolver resolver = new(entryPath);
    private readonly string directory = Path.GetDirectoryName(entryPath)!;

    protected override Assembly? Load(AssemblyName assemblyName)
    {
        if (sharedAssemblies.TryGetValue(assemblyName.Name!, out var shared)) return shared;
        return resolver.ResolveAssemblyToPath(assemblyName) is { } path
            ? LoadFromAssemblyPath(BundlePath(path))
            : null;
    }

    protected override IntPtr LoadUnmanagedDll(string name) => resolver.ResolveUnmanagedDllToPath(name) is { } path
        ? LoadUnmanagedDllFromPath(BundlePath(path))
        : IntPtr.Zero;

    private string BundlePath(string path)
    {
        var relative = Path.GetRelativePath(directory, path);
        if (Path.IsPathRooted(relative) || relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new FileLoadException("The plugin dependency must be inside the plugin directory.", path);
        var current = directory;
        foreach (var part in relative.Split(Path.DirectorySeparatorChar))
        {
            current = Path.Combine(current, part);
            if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw new FileLoadException("Plugin dependencies cannot use symbolic links.", path);
        }
        return path;
    }
}
