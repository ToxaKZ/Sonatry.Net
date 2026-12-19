using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;
using Sonatry.Api;
using Sonatry.Configuration;
using Sonatry.Core;
using Sonatry.Presentation;
using Sonatry.Application;

namespace Sonatry.Net.Host;

// Desktop and server clients share permissions, quotas and command semantics at this boundary.
public sealed class HostOperations(HostControlService workspace)
{
    public HostControlService Workspace => workspace;
    public HostCapabilities Capabilities(HostIdentity actor)
    {
        actor.Require("read");
        return workspace.Use(runtime => new HostCapabilities(workspace.Id, runtime.Configuration.ScopeId, runtime.Host.Modules,
            runtime.Configuration.Profiles, runtime.Configuration.ActiveProfile, workspace.ActiveInterfaces.Mcp && workspace.Options.McpControlEnabled, workspace.Options.MaximumImportBytes,
            workspace.Options.Unsupported, actor.Permissions.ToArray())
        {
            Interfaces = workspace.ActiveInterfaces
        });
    }
    public IReadOnlyList<SessionSnapshot> Sessions(HostIdentity actor)
    { actor.Require("read"); return workspace.Use(r => r.Sessions.List().Select(Sanitize).ToArray()); }
    public SessionSnapshot Session(HostIdentity actor, Guid id)
    {
        actor.Require("read");
        return workspace.Use(r =>
        {
            try { return Sanitize(r.Sessions.Get(id).Snapshot); }
            catch (SonatryException e) when (e.Code == "not_found") { return Sanitize(r.Archive.Get(id).Session); }
        });
    }
    public SessionSnapshot CreateSession(HostIdentity actor, CreateSessionCommand command)
    {
        actor.Require("control");
        actor.Require("read");
        var id = workspace.Commands.Execute("session", command.IdempotencyKey, command, () => workspace.Use(r =>
        {
            var profileId = command.ProfileId ?? r.Configuration.ActiveProfile;
            if (!r.Configuration.Profiles.TryGetValue(profileId, out var profile)) throw new SonatryException("invalid_profile", "Profile is not registered.");
            var path = workspace.ResolveInput(command.ImportId);
            var session = r.Sessions.Create(new(command.Title ?? "Imported WAV", [new("file", r.Configuration.FileSourceId, path)], profile), command.KeepAudio);
            session.Start();
            return session.Id;
        }), validate: () => workspace.Use(runtime =>
        {
            ValidateTitle(command.Title);
            _ = Profile(runtime, command.ProfileId);
            _ = workspace.ResolveInput(command.ImportId);
            return true;
        }));
        return Session(actor, id);
    }
    public Task<SessionSnapshot> CancelSessionAsync(HostIdentity actor, Guid id, bool confirmed = false)
    {
        actor.Require("control");
        RequireConfirmation(confirmed);
        return workspace.UseAsync(async r =>
        {
            await r.Sessions.CancelAsync(id);
            await r.Sessions.WaitForCompletionAsync(id);
            return Sanitize(r.Sessions.GetTranscript(id).Session);
        });
    }
    public Task<SessionSnapshot> StopSessionAsync(HostIdentity actor, Guid id)
    {
        actor.Require("control");
        return workspace.UseAsync(async r =>
        {
            await r.Sessions.StopAsync(id);
            return Sanitize(r.Sessions.GetTranscript(id).Session);
        });
    }
    public Task<IReadOnlyList<AudioCaptureStatus>> Capture(HostIdentity actor, CancellationToken token)
    {
        actor.Require("read");
        return workspace.UseAsync(r => r.Services.GetRequiredService<AudioCaptureService>().ListAsync(token));
    }
    public Task<AudioCapturePermission> RequestCapturePermission(HostIdentity actor, string sourceId, CancellationToken token)
    {
        actor.Require("control");
        return workspace.UseAsync(r => r.Services.GetRequiredService<AudioCaptureService>().RequestPermissionAsync(sourceId, token));
    }
    public async Task<SessionSnapshot> StartCapture(HostIdentity actor, CreateCaptureCommand command, CancellationToken token)
    {
        actor.Require("control");
        actor.Require("read");
        var id = await workspace.Commands.ExecuteAsync("capture", command.IdempotencyKey, command, () => workspace.UseAsync(async r =>
        {
            var profileId = command.ProfileId ?? r.Configuration.ActiveProfile;
            if (!r.Configuration.Profiles.TryGetValue(profileId, out var profile)) throw new SonatryException("invalid_profile", "Profile is not registered.");
            return (await r.Services.GetRequiredService<AudioCaptureService>().StartAsync(command.Title ?? "Live meeting", command.Selections, profile, token)).Id;
        }), validate: () => workspace.Use(runtime =>
        {
            ValidateTitle(command.Title);
            _ = Profile(runtime, command.ProfileId);
            runtime.Capture.ValidateSelections(command.Selections);
            return true;
        }));
        return Session(actor, id);
    }
    public TranscriptPage Transcript(HostIdentity actor, Guid id, int offset, int limit)
    {
        actor.Require("read"); Page(offset, limit);
        return workspace.Use(r =>
        {
            var document = r.Sessions.GetTranscript(id);
            var selected = document.Segments.Skip(offset).Take(limit).ToArray();
            if (JsonSerializer.SerializeToUtf8Bytes(selected, ApiJson.Options).Length > 1048576)
                throw new SonatryException("response_limit", "Transcript page exceeds 1 MiB; request a smaller limit.");
            return new TranscriptPage(Sanitize(document.Session), selected, offset, limit, offset + selected.Length < document.Segments.Count ? offset + selected.Length : null);
        });
    }
    public SegmentExcerpt Excerpt(HostIdentity actor, Guid id, Guid segmentId, int textOffset, int maxCharacters)
    {
        actor.Require("read");
        if (textOffset < 0 || maxCharacters is < 1 or > 8000) throw new ArgumentException("Text offset must be nonnegative; maxCharacters 1–8000.");
        return workspace.Use(r =>
        {
            var segment = r.Sessions.GetTranscript(id).Segments.FirstOrDefault(s => s.SegmentId == segmentId) ?? throw new SonatryException("not_found", "Segment not found.");
            if (textOffset > segment.Text.Length) throw new ArgumentException("Text offset exceeds segment length.");
            var text = segment.Text.Substring(textOffset, Math.Min(maxCharacters, segment.Text.Length - textOffset));
            return new SegmentExcerpt(segment with { Text = text }, textOffset, segment.Text.Length, textOffset + text.Length < segment.Text.Length ? textOffset + text.Length : null);
        });
    }
    public CallSession LiveSession(HostIdentity actor, Guid id) { actor.Require("read"); return workspace.Use(r => r.Sessions.Get(id)); }
    public CollectionPage<SessionSnapshot> Archive(HostIdentity actor, int offset, int limit)
    {
        actor.Require("read"); Page(offset, limit);
        var data = workspace.Use(r => r.Archive.List(offset, limit).Select(Sanitize).ToArray());
        return new(data, offset, limit, data.Length == limit ? offset + limit : null);
    }
    public CollectionPage<SearchHit> Search(HostIdentity actor, string query, int offset, int limit)
    {
        actor.Require("read"); Page(offset, limit);
        var data = workspace.Use(r => r.Archive.Search(query, offset, limit));
        return new(data, offset, limit, data.Count == limit ? offset + limit : null);
    }
    public JobSnapshot StartAnalysis(HostIdentity actor, AnalysisCommand command)
    {
        actor.Require("control");
        if (command.Goals is null || command.Goals.Count > 16 || command.Goals.Any(g => string.IsNullOrWhiteSpace(g) || g.Length > 500))
            throw new ArgumentException("Provide up to 16 goals of 1–500 characters.");
        var id = workspace.Commands.Execute("analysis", command.IdempotencyKey, command, () => workspace.Use(r =>
        {
            _ = r.Archive.Get(command.SessionId);
            return workspace.Jobs.Start(command.SessionId, "meeting-analysis", async token => (await Notes(r).AnalyzeAsync(command.SessionId, r.Configuration.ScopeId, command.Goals, token)).Id).Id;
        }), validate: () => workspace.Use(runtime =>
        {
            _ = runtime.Archive.Get(command.SessionId);
            return true;
        }));
        return workspace.Jobs.Get(id);
    }
    public JobSnapshot Job(HostIdentity actor, Guid id) { actor.Require("read"); return workspace.Jobs.Get(id); }
    public CollectionPage<JobSnapshot> Jobs(HostIdentity actor, int offset, int limit)
    {
        actor.Require("read"); Page(offset, limit);
        var data = workspace.Jobs.List(offset, limit + 1);
        return new(data.Take(limit).ToArray(), offset, limit, data.Count > limit ? offset + limit : null);
    }
    public JobSnapshot CancelJob(HostIdentity actor, Guid id, bool confirmed = false)
    { actor.Require("control"); RequireConfirmation(confirmed); return workspace.Jobs.Cancel(id); }
    public AnalysisResult Analysis(HostIdentity actor, Guid id) { actor.Require("read"); return workspace.Use(r => Notes(r).Get(id)); }
    public IReadOnlyList<DerivedArtifact> Artifacts(HostIdentity actor, Guid id, string kind, int offset, int limit)
    {
        actor.Require("read"); Page(offset, limit);
        if (limit > 10 || string.IsNullOrWhiteSpace(kind) || kind.Length > 64) throw new ArgumentException("Artifact limit is 1–10; provide a valid kind.");
        return workspace.Use(r => { _ = r.Archive.Get(id); return r.Artifacts.ListSessionArtifacts(id, kind, offset, limit, r.Configuration.ScopeId); });
    }
    public IReadOnlyList<DerivedArtifact> ArtifactsForSources(HostIdentity actor, Guid id, string kind, IReadOnlyList<SourceReference> sources)
    {
        actor.Require("read");
        if (string.IsNullOrWhiteSpace(kind) || kind.Length > 64 || sources is null || sources.Count is < 1 or > 100)
            throw new ArgumentException("Provide an artifact kind and 1–100 source references.");
        return workspace.Use(runtime =>
        {
            _ = runtime.Archive.Get(id);
            return runtime.Artifacts.FindSessionArtifacts(id, kind, sources, runtime.Configuration.ScopeId);
        });
    }
    public IReadOnlyList<ProcessorStatus> Postprocessing(HostIdentity actor, Guid id)
    {
        actor.Require("read"); _ = Session(actor, id);
        return workspace.Use(r => r.Postprocessing.States(id).Select(p => new ProcessorStatus(p.SessionId, p.ProcessorId, p.Status, p.Processed, p.Error)).ToArray());
    }
    public IReadOnlyList<PanelDefinition> Panels(HostIdentity actor, string screen)
    { actor.Require("read"); ValidateScreen(screen); return workspace.Use(r => r.Panels.List(screen)); }
    public Task<PanelSnapshot> Panel(HostIdentity actor, string id, string screen, Guid? sessionId, CancellationToken token,
        IReadOnlyList<SourceReference>? sources = null, SourceReference? selectedSource = null)
    {
        actor.Require("read"); ValidateScreen(screen);
        return workspace.UseAsync(r => r.Panels.ReadAsync(id, Context(r, screen, sessionId, sources, selectedSource), token));
    }
    public Task<IReadOnlyList<PanelSnapshot>> ReadPanels(HostIdentity actor, PanelReadCommand command, CancellationToken token)
    {
        actor.Require("read");
        return workspace.UseAsync(async runtime =>
        {
            var context = Context(runtime, command.Screen, command.SessionId, command.Sources, command.SelectedSource);
            var panels = runtime.Panels.List(command.Screen);
            return (IReadOnlyList<PanelSnapshot>)await Task.WhenAll(panels.Select(panel => runtime.Panels.ReadAsync(panel.Id, context, token)));
        });
    }
    public Task PanelAction(HostIdentity actor, string id, PanelActionCommand command, CancellationToken token)
    {
        actor.Require("control"); ValidateScreen(command.Screen);
        if (command.Input is null || command.Input.Count > 16 || command.Input.Any(p => p.Value is null || p.Value.Length > 10000)) throw new ArgumentException("Panel action input exceeds limits.");
        return workspace.UseAsync(async r =>
        {
            var context = Context(r, command.Screen, command.SessionId, command.Sources, command.SelectedSource);
            await r.Panels.InvokeAsync(id, context, command.ActionId, command.Input, command.Confirmed, token);
            return true;
        });
    }
    public IReadOnlyList<SessionQueryDefinition> ListSessionQueries(HostIdentity actor)
    {
        actor.Require("read");
        return workspace.Use(runtime => runtime.Queries.List());
    }
    public Task<JsonElement> ReadSessionQueryAsync(HostIdentity actor, string id, Guid sessionId, CancellationToken token)
    {
        actor.Require("read");
        return workspace.UseAsync(runtime => runtime.Queries.ReadAsync(id, sessionId, token).AsTask());
    }
    public Task<JsonElement> ReadSessionQueryToolAsync(HostIdentity actor, string tool, Guid sessionId, CancellationToken token)
    {
        actor.Require("read");
        return workspace.UseAsync(runtime =>
        {
            var query = runtime.Queries.List().FirstOrDefault(definition => definition.McpTool is not null && definition.McpTool == tool)
                ?? throw new SonatryException("not_found", "The session query tool is unavailable.");
            return runtime.Queries.ReadAsync(query.Id, sessionId, token).AsTask();
        });
    }
    public ConfigurationSnapshot Configuration(HostIdentity actor) { actor.Require("configure"); return workspace.Configuration(); }
    public Task<RecognitionPreviewResult> PreviewAsync(HostIdentity actor, Guid importId, RecognitionPreviewOptions options, CancellationToken token = default)
    {
        actor.Require("control");
        actor.Require("configure");
        return workspace.UseAsync(_ => workspace.Preview.RunAsync(workspace.ResolveInput(importId), options, token));
    }
    public ConfigurationSnapshot SavePreview(HostIdentity actor, RecognitionPreviewResult result)
    {
        actor.Require("configure");
        ArgumentNullException.ThrowIfNull(result);
        result.ValidateForSave();
        workspace.SaveConfiguration(result.Options.Configuration, result.Options.BaseRevision);
        return workspace.Configuration();
    }
    public async Task<ConfigurationSnapshot> PutConfiguration(HostIdentity actor, ConfigurationUpdate update)
    {
        actor.Require("configure");
        if (update.Reload && workspace.Busy()) throw new SonatryException("host_busy", "Host has active work; save settings without reload or wait.");
        workspace.SaveConfiguration(update.Configuration, update.ExpectedRevision);
        return update.Reload ? await workspace.ReloadAsync() : workspace.Configuration();
    }
    public ConfigurationSnapshot MutateConfiguration(HostIdentity actor, ConfigurationMutation mutation)
    { actor.Require("configure"); workspace.Mutate(mutation); return workspace.Configuration(); }
    public Task<ConfigurationSnapshot> Reload(HostIdentity actor) { actor.Require("configure"); return workspace.ReloadAsync(); }
    public IReadOnlyList<string> Credentials(HostIdentity actor) { actor.Require("configure"); return CredentialService.ForConfiguration(workspace.Settings.Path).ListNames(); }
    public void SetCredential(HostIdentity actor, string name, string value) { actor.Require("configure"); ArgumentNullException.ThrowIfNull(value); CredentialService.ForConfiguration(workspace.Settings.Path).Set(name, value); }
    public bool RemoveCredential(HostIdentity actor, string name, bool confirmed = false)
    { actor.Require("configure"); RequireConfirmation(confirmed); return CredentialService.ForConfiguration(workspace.Settings.Path).Remove(name); }
    public string Notes(HostIdentity actor, Guid id) { actor.Require("read"); return workspace.Use(r => r.Archive.GetNotes(id)); }
    public MeetingNotesSnapshot NotesSnapshot(HostIdentity actor, Guid id)
    { actor.Require("read"); return workspace.Use(r => r.Archive.GetNotesSnapshot(id)); }
    public MeetingNotesSnapshot SetNotes(HostIdentity actor, Guid id, string text, int? expectedRevision = null)
    {
        actor.Require("control"); ArgumentNullException.ThrowIfNull(text);
        var revision = RequireRevision(expectedRevision);
        return workspace.Use(r => r.Archive.UpdateNotes(id, text, revision));
    }
    public DerivedArtifact EditDraft(HostIdentity actor, Guid id, string text, int? expectedRevision = null)
    {
        actor.Require("control"); ArgumentNullException.ThrowIfNull(text);
        var revision = RequireRevision(expectedRevision);
        return workspace.Use(r => Notes(r).EditDraft(id, text, revision));
    }
    public DerivedArtifact EditGoal(HostIdentity actor, Guid id, GoalUpdate update)
    {
        actor.Require("control");
        var revision = RequireRevision(update.ExpectedRevision);
        return workspace.Use(r => Notes(r).EditGoal(id, update.Goal, update.Status, revision));
    }
    public IReadOnlyList<Obligation> Obligations(HostIdentity actor, int offset, int limit)
    { actor.Require("read"); Page(offset, limit); return workspace.Use(r => Notes(r).Obligations(r.Configuration.ScopeId, offset, limit)); }
    public IReadOnlyList<Obligation> TaskProposals(HostIdentity actor, Guid sessionId, int offset, int limit)
    {
        actor.Require("read"); Page(offset, limit);
        return workspace.Use(r => Notes(r).TaskProposals(sessionId, r.Configuration.ScopeId, offset, limit));
    }
    public Obligation ReviewTaskProposal(HostIdentity actor, Guid sessionId, Guid id, TaskProposalDecision decision)
    {
        actor.Require("control");
        return workspace.Use(r => Notes(r).ReviewTaskProposal(sessionId, r.Configuration.ScopeId, id, decision.Revision, decision.Decision));
    }
    public void EditObligation(HostIdentity actor, Guid id, ObligationUpdate update)
    {
        actor.Require("control");
        if (id != update.Id) throw new ArgumentException("Obligation ID mismatch.");
        workspace.Use(runtime =>
        {
            Notes(runtime).EditObligation(runtime.Configuration.ScopeId, id, update.Revision, update.Text, update.Owner, update.Due, update.Status);
            return true;
        });
    }
    public object Agenda(HostIdentity actor) { actor.Require("read"); return workspace.Use(r => Notes(r).Agenda(r.Configuration.ScopeId)); }
    public Task DeleteMeeting(HostIdentity actor, Guid id, bool confirmed = false)
    {
        actor.Require("control");
        RequireConfirmation(confirmed);
        return workspace.UseAsync(async runtime =>
        {
            await runtime.Archive.DeleteAsync(id);
            if (workspace.Options.AfterDelete is not null) await workspace.Options.AfterDelete(id);
            return true;
        });
    }
    public IReadOnlyList<AudioTrackInfo> Audio(HostIdentity actor, Guid id)
    { actor.Require("read"); return workspace.Use(r => r.Archive.GetAudio(id).Select(a => new AudioTrackInfo(a.TrackId)).ToArray()); }
    public string AudioPath(HostIdentity actor, Guid id, string trackId)
    {
        actor.Require("read"); return workspace.Use(r => r.Archive.GetAudio(id).FirstOrDefault(a => a.TrackId == trackId)?.Path ?? throw new SonatryException("not_found", "Retained audio track not found."));
    }
    private static IMeetingNotes Notes(HostRuntime runtime)
        => runtime.Services.GetService<IMeetingNotes>() ?? throw new SonatryException("feature_unavailable", "The Notes module is not registered in this host.");
    private static SessionProfile Profile(HostRuntime runtime, string? id)
        => runtime.Configuration.Profiles.TryGetValue(id ?? runtime.Configuration.ActiveProfile, out var profile)
            ? profile : throw new SonatryException("invalid_profile", "Profile is not registered.");
    private static void ValidateTitle(string? title)
    {
        if (title is not null && (string.IsNullOrWhiteSpace(title) || title.Length > 256))
            throw new ArgumentException("Provide a title of 1–256 characters.");
    }
    private static void RequireConfirmation(bool confirmed)
    {
        if (!confirmed) throw new SonatryException("confirmation_required", "Confirm this specific action before executing it.");
    }
    private static int RequireRevision(int? revision)
        => revision is >= 0 ? revision.Value : throw new SonatryException("revision_conflict", "Read the current snapshot and provide its expectedRevision before editing it.");
    private static PanelContext Context(HostRuntime runtime, string screen, Guid? id,
        IReadOnlyList<SourceReference>? sources = null, SourceReference? selectedSource = null)
        => PanelContextHydration.Hydrate(new(screen, id) { Sources = sources ?? [], SelectedSource = selectedSource },
            id.HasValue ? runtime.Sessions.GetTranscript(id.Value) : null);
    private static SessionSnapshot Sanitize(SessionSnapshot snapshot) => snapshot with { Tracks = snapshot.Tracks.Select(t => t with { Location = "managed-audio" }).ToArray() };
    private static void Page(int offset, int limit) { if (offset is < 0 or > int.MaxValue - 100 || limit is < 1 or > 100) throw new ArgumentException("Offset must be nonnegative and below 2147483548; limit 1–100."); }
    private static void ValidateScreen(string screen) { if (string.IsNullOrWhiteSpace(screen) || screen.Length > 64) throw new ArgumentException("Invalid panel screen."); }
}
