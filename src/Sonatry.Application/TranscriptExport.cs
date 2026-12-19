using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Sonatry.Application;

public static class TranscriptExport
{
    public static JsonSerializerOptions JsonOptions { get; } = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { HideTrackLocations } }
    };

    private static void HideTrackLocations(JsonTypeInfo info)
    {
        if (info.Type == typeof(TrackInput))
            info.Properties.Single(property => property.Name == "location").Get = _ => "managed-audio";
    }

    public static Task WriteJsonAsync(TranscriptDocument document, string path, CancellationToken token = default)
        => WriteFileAsync(path, stream => JsonSerializer.SerializeAsync(stream, document, JsonOptions, token), token);

    public static string Text(TranscriptDocument document, string format) => format switch
    {
        "md" or "markdown" => Markdown(document),
        "srt" => SubtitleExport.Srt(document),
        "vtt" => SubtitleExport.WebVtt(document),
        _ => throw new ArgumentException("Export formats: json, markdown, srt, vtt.", nameof(format))
    };

    public static Task WriteTextAsync(TranscriptDocument document, string format, string path, CancellationToken token = default)
    {
        var text = Text(document, format);
        return WriteFileAsync(path, async stream =>
        {
            await using var writer = new StreamWriter(stream, leaveOpen: true);
            await writer.WriteAsync(text.AsMemory(), token);
        }, token);
    }

    private static async Task WriteFileAsync(string path, Func<Stream, Task> write, CancellationToken token)
    {
        var fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        var temporary = fullPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        try
        {
            await using (var stream = new FileStream(temporary, options)) await write(stream);
            token.ThrowIfCancellationRequested();
            File.Move(temporary, fullPath, true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    public static string Markdown(TranscriptDocument document)
    {
        var text = new StringBuilder().Append("# ").AppendLine(document.Session.Title).AppendLine();
        foreach (var segment in document.Segments)
            text.Append('[').Append(segment.Start.ToString(@"hh\:mm\:ss\.fff")).Append("] ")
                .Append(segment.TrackId).Append(": ").AppendLine(segment.Text).AppendLine();
        return text.ToString();
    }
}
