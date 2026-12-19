using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace Sonatry.Net.Host;

internal static class PluginBundleFingerprint
{
    private const int MaximumFiles = 4096;

    public static string Read(string directory)
    {
        var files = new List<string>();
        var pending = new Stack<string>();
        pending.Push(directory);
        while (pending.TryPop(out var current))
        {
            if (new DirectoryInfo(current).LinkTarget is not null)
                throw new IOException("Plugin bundles cannot contain symbolic links.");
            foreach (var child in Directory.EnumerateDirectories(current)) pending.Push(child);
            foreach (var path in Directory.EnumerateFiles(current))
            {
                if (new FileInfo(path).LinkTarget is not null)
                    throw new IOException("Plugin bundles cannot contain symbolic links.");
                if (path.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase)) continue;
                if (files.Count >= MaximumFiles) throw new IOException("Plugin bundle contains too many files.");
                files.Add(path);
            }
        }

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var length = new byte[sizeof(long)];
        var buffer = new byte[65536];
        foreach (var path in files.Order(StringComparer.Ordinal))
        {
            var name = Encoding.UTF8.GetBytes(Path.GetRelativePath(directory, path).Replace(Path.DirectorySeparatorChar, '/'));
            BinaryPrimitives.WriteInt64LittleEndian(length, name.Length);
            hash.AppendData(length); hash.AppendData(name);
            using var stream = File.OpenRead(path);
            BinaryPrimitives.WriteInt64LittleEndian(length, stream.Length);
            hash.AppendData(length);
            int read;
            while ((read = stream.Read(buffer)) > 0) hash.AppendData(buffer.AsSpan(0, read));
        }
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }
}
