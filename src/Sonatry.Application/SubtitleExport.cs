using System.Globalization;
using System.Text;

namespace Sonatry.Application;

public static class SubtitleExport
{
    private const int LineLength = 42;

    public static string Srt(TranscriptDocument document) => Render(document, webVtt: false);
    public static string WebVtt(TranscriptDocument document) => Render(document, webVtt: true);

    private static string Render(TranscriptDocument document, bool webVtt)
    {
        var output = new StringBuilder(webVtt ? "WEBVTT\n\n" : "");
        var segments = document.Segments.Where(segment => segment.SessionId == document.Session.Id)
            .GroupBy(segment => segment.SegmentId)
            .Select(group => group.MaxBy(segment => segment.Revision)!)
            .Where(segment => segment.IsFinal && segment.Start >= TimeSpan.Zero && segment.End > segment.Start)
            .OrderBy(segment => segment.Start).ThenBy(segment => segment.End);
        var number = 0;
        foreach (var segment in segments)
        {
            var lines = Wrap(segment.Text).ToArray();
            if (lines.Length == 0) continue;
            if (!webVtt) output.Append((++number).ToString(CultureInfo.InvariantCulture)).Append('\n');
            var start = segment.Start.Ticks / TimeSpan.TicksPerMillisecond;
            var end = Math.DivRem(segment.End.Ticks, TimeSpan.TicksPerMillisecond, out var remainder);
            if (remainder > 0) end++;
            var separator = webVtt ? '.' : ',';
            output.Append(Timestamp(start, separator)).Append(" --> ").Append(Timestamp(end, separator)).Append('\n');
            foreach (var line in lines)
                output.Append(webVtt ? EscapeWebVtt(line) : line).Append('\n');
            output.Append('\n');
        }
        return output.ToString();
    }

    private static string Timestamp(long milliseconds, char separator)
        => FormattableString.Invariant($"{milliseconds / 3_600_000:00}:{milliseconds / 60_000 % 60:00}:{milliseconds / 1000 % 60:00}{separator}{milliseconds % 1000:000}");

    private static string EscapeWebVtt(string line)
        => line.Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal);

    private static IEnumerable<string> Wrap(string text)
    {
        var readable = string.Concat(text.Where(character => !char.IsControl(character) || char.IsWhiteSpace(character)));
        var line = new StringBuilder();
        var length = 0;
        foreach (var word in readable.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            var elements = StringInfo.ParseCombiningCharacters(word);
            if (length > 0 && length + 1 + elements.Length > LineLength)
            {
                yield return line.ToString();
                line.Clear();
                length = 0;
            }
            var offset = 0;
            while (elements.Length - offset > LineLength)
            {
                yield return word[elements[offset]..elements[offset + LineLength]];
                offset += LineLength;
            }

            if (length > 0) { line.Append(' '); length++; }
            var start = elements[offset];
            line.Append(word, start, word.Length - start);
            length += elements.Length - offset;
        }
        if (length > 0) yield return line.ToString();
    }
}
