using System.Reflection;
using System.Text.Json;
using Sonatry.Configuration;

namespace Sonatry.Net.Host;

public sealed class PluginDirectory
{
    private readonly string root;
    private readonly PluginCatalog? installed;
    private readonly IReadOnlyList<Assembly> sharedContractAssemblies;
    private readonly object sync = new();
    private readonly Dictionary<string, (DirectoryPlugin Package, IPlugin Plugin)> loaded = new(StringComparer.Ordinal);

    public PluginDirectory(string configurationPath, PluginCatalog? installed = null)
        : this(configurationPath, installed, sharedContracts: null) { }

    public PluginDirectory(string configurationPath, PluginCatalog? installed, IReadOnlyList<Assembly>? sharedContracts)
    {
        root = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(configurationPath))!, "plugins");
        this.installed = installed;
        sharedContractAssemblies = sharedContracts?.ToArray() ?? [];
    }

    public PluginCatalog Read()
    {
        lock (sync)
        {
            var builtIns = installed ?? new PluginCatalog([]);
            if (!Directory.Exists(root)) return builtIns;

            var issues = new List<string>();
            var packages = ReadPackages(issues);
            var plugins = builtIns.Types.Values.ToList();
            foreach (var group in packages.GroupBy(package => package.Definition.Type, StringComparer.Ordinal))
            {
                if (builtIns.Types.ContainsKey(group.Key) || group.Count() > 1)
                {
                    issues.Add($"Тип модуля «{group.Key}» уже объявлен. У каждой папки должен быть уникальный тип.");
                    continue;
                }
                var package = group.Single();
                if (loaded.TryGetValue(group.Key, out var current) && !current.Package.Matches(package))
                {
                    issues.Add(RestartRequired(group.Key));
                    continue;
                }
                plugins.Add(package);
            }
            return new PluginCatalog(plugins, issues.ToArray());
        }
    }

    internal IPlugin Load(DirectoryPlugin package)
    {
        lock (sync)
        {
            var type = package.Definition.Type;
            if (PluginBundleFingerprint.Read(Path.GetDirectoryName(package.EntryPath)!) != package.BundleFingerprint)
                throw new SonatryException("plugin_restart_required", RestartRequired(type));
            if (loaded.TryGetValue(type, out var current))
            {
                if (!current.Package.Matches(package)) throw new SonatryException("plugin_restart_required", RestartRequired(type));
                return current.Plugin;
            }

            PluginLoadContext? context = null;
            try
            {
                RequireRegularFile(package.EntryPath);
                var dependencies = Path.ChangeExtension(package.EntryPath, ".deps.json");
                RequireRegularFile(dependencies);
                PluginDependencyFile.Validate(dependencies);
                context = new PluginLoadContext(package.EntryPath, sharedContractAssemblies);
                var assembly = context.LoadFromAssemblyPath(package.EntryPath);
                var entry = assembly.GetType(package.Manifest.EntryType, throwOnError: true)!;
                if (!typeof(IPlugin).IsAssignableFrom(entry) || !entry.IsPublic || entry.IsAbstract)
                    throw new InvalidOperationException("Точка входа должна быть открытым классом IPlugin.");
                var plugin = (IPlugin)Activator.CreateInstance(entry)!;
                if (JsonSerializer.Serialize(package.Definition) != JsonSerializer.Serialize(plugin.Definition))
                    throw new InvalidOperationException("Схема настроек DLL отличается от plugin.json.");
                loaded.Add(type, (package, plugin));
                return plugin;
            }
            catch (Exception error)
            {
                context?.Unload();
                var detail = error is TargetInvocationException { InnerException: { } inner } ? inner.Message : error.Message;
                throw new SonatryException("plugin_load_failed", $"Не удалось загрузить модуль «{type}». {detail}", error);
            }
        }
    }

    private List<DirectoryPlugin> ReadPackages(List<string> issues)
    {
        var packages = new List<DirectoryPlugin>();
        try
        {
            if (new DirectoryInfo(root).LinkTarget is not null)
                throw new IOException("Папка plugins должна быть обычным каталогом.");
            foreach (var folder in new DirectoryInfo(root).EnumerateDirectories().OrderBy(folder => folder.Name, StringComparer.Ordinal))
            {
                if (folder.Name.StartsWith(".", StringComparison.Ordinal)) continue;
                var manifestPath = Path.Combine(folder.FullName, PluginManifest.FileName);
                if (!File.Exists(manifestPath)) continue;
                try { packages.Add(ReadPackage(folder, manifestPath)); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or SonatryException)
                {
                    issues.Add($"{folder.Name} · {error.Message}");
                }
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            issues.Add($"Папка plugins · {error.Message}");
        }
        return packages;
    }

    private DirectoryPlugin ReadPackage(DirectoryInfo folder, string manifestPath)
    {
        if (folder.LinkTarget is not null) throw new IOException("Папка модуля должна быть обычным каталогом.");
        RequireRegularFile(manifestPath);
        if (new FileInfo(manifestPath).Length > 65536) throw new IOException("Размер plugin.json превышает 64 КиБ.");
        var manifest = JsonSerializer.Deserialize<PluginManifest>(File.ReadAllText(manifestPath), ConfigurationStore.JsonOptions)
            ?? throw new JsonException("Пустой plugin.json.");
        if (manifest.ApiVersion != PluginManifest.CurrentApiVersion)
            throw new SonatryException("incompatible_plugin", $"Модулю нужен API {manifest.ApiVersion}, сервер поддерживает API {PluginManifest.CurrentApiVersion}.");

        var definition = manifest.Definition;
        if (string.IsNullOrWhiteSpace(manifest.Version) || manifest.Version.Length > 64 ||
            string.IsNullOrWhiteSpace(manifest.EntryType) || manifest.EntryType.Length > 256 ||
            string.IsNullOrWhiteSpace(manifest.EntryAssembly) || manifest.EntryAssembly.IndexOfAny(['/', '\\', ':', '\0']) >= 0 ||
            !manifest.EntryAssembly.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ||
            definition is null || definition.Roles is null || definition.Roles.Count is < 1 or > 4 ||
            definition.Roles.Any(role => role is not ("host" or "server" or "client" or "tui")) ||
            definition.Roles.Distinct(StringComparer.Ordinal).Count() != definition.Roles.Count ||
            !ConfigurationStore.ValidId(definition.Type) || !ConfigurationStore.ValidId(definition.Category) ||
            string.IsNullOrWhiteSpace(definition.Description) || definition.Parameters is null || definition.Parameters.Count > 32 ||
            definition.Parameters.Any(parameter => parameter is null || !ConfigurationStore.ValidId(parameter.Key) ||
                string.IsNullOrWhiteSpace(parameter.Description) || string.IsNullOrWhiteSpace(parameter.Kind) ||
                parameter.Choices?.Any(choice => choice is null) == true) ||
            definition.Capabilities is { } capabilities && (capabilities.Count > 32 ||
                capabilities.Any(capability => !ConfigurationStore.ValidId(capability)) || capabilities.Distinct(StringComparer.Ordinal).Count() != capabilities.Count) ||
            definition.Parameters.Select(parameter => parameter.Key).Distinct(StringComparer.Ordinal).Count() != definition.Parameters.Count)
            throw new SonatryException("invalid_plugin_manifest", "Проверьте точку входа и схему настроек в plugin.json.");

        foreach (var parameter in definition.Parameters)
            PluginParameterValidator.Validate(parameter, parameter.Default);
        var entryPath = Path.Combine(folder.FullName, manifest.EntryAssembly);
        RequireRegularFile(entryPath);
        RequireRegularFile(Path.ChangeExtension(entryPath, ".deps.json"));
        return new DirectoryPlugin(this, manifest, entryPath, JsonSerializer.Serialize(manifest), PluginBundleFingerprint.Read(folder.FullName));
    }

    private static void RequireRegularFile(string path)
    {
        var file = new FileInfo(path);
        if (!file.Exists || file.LinkTarget is not null)
            throw new IOException($"Нужен обычный файл {file.Name}.");
    }

    private static string RestartRequired(string type)
        => $"Изменилась сборка «{type}». Перезапустите сервер для загрузки новой версии.";
}
