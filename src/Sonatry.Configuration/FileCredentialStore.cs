using System.Text;
using System.Text.RegularExpressions;

namespace Sonatry.Configuration;

public sealed class FileCredentialStore : ICredentialStore
{
    private const int MaximumSecretLength = 16384;
    private const UnixFileMode PrivateDirectoryPermissions = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
    private const UnixFileMode PrivateFilePermissions = UnixFileMode.UserRead | UnixFileMode.UserWrite;
    private readonly string directory;
    private readonly object sync = new();

    public FileCredentialStore(string directory)
    {
        this.directory = Path.GetFullPath(directory);
    }

    public IReadOnlyList<string> ListNames()
    {
        lock (sync)
        {
            if (!Directory.Exists(directory))
                return [];

            EnsurePrivateDirectory();
            return Directory.EnumerateFiles(directory, "*.secret")
                .Where(path => new FileInfo(path).LinkTarget is null)
                .Select(Path.GetFileNameWithoutExtension)
                .OfType<string>()
                .Where(IsValidName)
                .Order(StringComparer.Ordinal)
                .ToArray();
        }
    }

    public string? Get(string name)
    {
        var path = CredentialPath(name);
        lock (sync)
        {
            if (!Directory.Exists(directory))
                return null;

            EnsurePrivateDirectory();
            if (!File.Exists(path))
                return null;

            EnsurePrivateFile(path);
            using var stream = new FileStream(path, System.IO.FileMode.Open, FileAccess.Read, FileShare.Read);
            if (stream.Length > MaximumSecretLength)
                throw new SonatryException("invalid_credential", "Stored credential exceeds the size limit.");

            using var reader = new StreamReader(stream, Encoding.UTF8);
            return ValidateSecret(reader.ReadToEnd());
        }
    }

    public void Set(string name, string secret)
    {
        var path = CredentialPath(name);
        secret = ValidateSecret(secret);
        lock (sync)
        {
            EnsureDirectoryForWrite();
            if (File.Exists(path))
                EnsurePrivateFile(path);

            var temporary = Path.Combine(directory, "." + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                var options = new FileStreamOptions
                {
                    Mode = System.IO.FileMode.CreateNew,
                    Access = FileAccess.Write,
                    Share = FileShare.None
                };
                if (!OperatingSystem.IsWindows())
                    options.UnixCreateMode = PrivateFilePermissions;

                using (var stream = new FileStream(temporary, options))
                {
                    var bytes = Encoding.UTF8.GetBytes(secret);
                    stream.Write(bytes);
                    stream.Flush(flushToDisk: true);
                }

                File.Move(temporary, path, overwrite: true);
            }
            finally
            {
                if (File.Exists(temporary))
                    File.Delete(temporary);
            }
        }
    }

    public bool Remove(string name)
    {
        var path = CredentialPath(name);
        lock (sync)
        {
            if (!Directory.Exists(directory))
                return false;

            EnsurePrivateDirectory();
            var info = new FileInfo(path);
            if (!info.Exists && info.LinkTarget is null)
                return false;

            File.Delete(path);
            return true;
        }
    }

    private string CredentialPath(string name)
    {
        if (!IsValidName(name))
            throw new SonatryException("invalid_credential_name", "Credential names must use 1–64 letters, numbers, dots, underscores or hyphens, starting with a letter.");

        return Path.Combine(directory, name + ".secret");
    }

    private static bool IsValidName(string name)
        => Regex.IsMatch(name, @"^[A-Za-z][A-Za-z0-9._-]{0,63}$", RegexOptions.CultureInvariant);

    private static string ValidateSecret(string secret)
    {
        secret = secret.Trim();
        if (secret.Length == 0 || Encoding.UTF8.GetByteCount(secret) > MaximumSecretLength || secret.Any(char.IsWhiteSpace) || secret.Any(char.IsControl))
            throw new SonatryException("invalid_credential", "Provide a nonempty API key/token without whitespace, at most 16 KiB.");

        return secret;
    }

    private void EnsureDirectoryForWrite()
    {
        if (Directory.Exists(directory))
        {
            if (new DirectoryInfo(directory).LinkTarget is not null)
                throw new SonatryException("unsafe_credential_store", "Credential storage cannot be a symbolic link.");

            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(directory, PrivateDirectoryPermissions);
        }
        else if (OperatingSystem.IsWindows())
            Directory.CreateDirectory(directory);
        else
            Directory.CreateDirectory(directory, PrivateDirectoryPermissions);

        EnsurePrivateDirectory();
    }

    private void EnsurePrivateDirectory()
    {
        if (new DirectoryInfo(directory).LinkTarget is not null)
            throw new SonatryException("unsafe_credential_store", "Credential storage cannot be a symbolic link.");

        if (!OperatingSystem.IsWindows() && (File.GetUnixFileMode(directory) & ~PrivateDirectoryPermissions) != 0)
            throw new SonatryException("credential_permissions", "Credential directory must be accessible only to the current user (0700).");
    }

    private static void EnsurePrivateFile(string path)
    {
        if (new FileInfo(path).LinkTarget is not null)
            throw new SonatryException("unsafe_credential_store", "Credential files cannot be symbolic links.");

        if (!OperatingSystem.IsWindows() && (File.GetUnixFileMode(path) & ~PrivateFilePermissions) != 0)
            throw new SonatryException("credential_permissions", "Credential file must be accessible only to the current user (0600).");
    }
}
