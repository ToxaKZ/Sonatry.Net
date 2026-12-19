namespace Sonatry.Presentation;

public static class PanelContextHydration
{
    public static PanelContext Hydrate(PanelContext requested, TranscriptDocument? document)
    {
        if (string.IsNullOrWhiteSpace(requested.Screen) || requested.Screen.Length > 64 || requested.Sources is null ||
            requested.Sources.Count > 100 || requested.Sources.Any(source => source is null || source.SegmentId == Guid.Empty || source.Revision < 1) ||
            requested.SelectedSource is { } selected && (selected.SegmentId == Guid.Empty || selected.Revision < 1))
            throw new SonatryException("invalid_panel_context", "Provide a screen, at most 100 visible source references and an optional selected source.");
        var sources = requested.Sources.Distinct().ToArray();
        if (requested.SessionId is null)
        {
            if (sources.Length > 0 || requested.SelectedSource is not null)
                throw new SonatryException("invalid_panel_context", "Source references require a session.");
            return requested with { Session = null, Sources = Array.AsReadOnly(sources) };
        }
        if (document is null || document.Session.Id != requested.SessionId)
            throw new SonatryException("not_found", "The panel session is unavailable.");
        var available = document.Segments.Where(segment => segment.SessionId == document.Session.Id)
            .Select(segment => new SourceReference(segment.SegmentId, segment.Revision)).ToHashSet();
        if (sources.Any(source => !available.Contains(source)) || requested.SelectedSource is { } source && !available.Contains(source))
            throw new SonatryException("revision_conflict", "The panel references a source outside this session or an outdated revision. Refresh the transcript.");
        return requested with
        {
            Session = document.Session with { Tracks = document.Session.Tracks.Select(track => track with { Location = "managed-audio" }).ToArray() },
            Sources = Array.AsReadOnly(sources)
        };
    }
}
