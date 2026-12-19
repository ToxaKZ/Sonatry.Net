using System.Text.Json;

namespace Sonatry.Net.Host;

public sealed class FileJobStore : IJobStore, IDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };
    private readonly string path;
    private readonly FileStream ownership;

    public FileJobStore(string path)
    {
        this.path = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(this.path)!);
        var options = new FileStreamOptions { Mode = FileMode.OpenOrCreate, Access = FileAccess.ReadWrite, Share = FileShare.None };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        try { ownership = new FileStream(this.path + ".lock", options); }
        catch (IOException error)
        {
            throw new SonatryException("jobs_in_use", "Another host owns this job history. Connect to it or choose another configuration.", error);
        }
    }

    public static FileJobStore ForConfiguration(string configurationPath)
        => new(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(configurationPath))!, "server-jobs.json"));

    public IReadOnlyDictionary<Guid, JobSnapshot> Read()
    {
        ObjectDisposedException.ThrowIf(ownership.SafeFileHandle.IsClosed, this);
        if (!File.Exists(path)) return new Dictionary<Guid, JobSnapshot>();
        if (new FileInfo(path).Length > 2097152) throw new IOException("Host state file exceeds 2 MiB.");
        return JsonSerializer.Deserialize<Dictionary<Guid, JobSnapshot>>(File.ReadAllText(path), Json) ?? [];
    }

    public void Write(IReadOnlyDictionary<Guid, JobSnapshot> jobs)
    {
        ObjectDisposedException.ThrowIf(ownership.SafeFileHandle.IsClosed, this);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
            if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            using (var stream = new FileStream(temporary, options))
            {
                JsonSerializer.Serialize(stream, jobs, Json);
                stream.Flush(true);
            }
            File.Move(temporary, path, true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    public void Dispose() => ownership.Dispose();
}
