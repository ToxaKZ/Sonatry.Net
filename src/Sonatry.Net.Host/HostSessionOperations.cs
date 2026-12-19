using Sonatry.Api;
using Sonatry.Configuration;

namespace Sonatry.Net.Host;

internal static class HostSessionOperations
{
    public static void Register(HostOperationBuilder b, HostOperations o)
    {
        b.Add<EmptyOperationInput, HostCapabilities>("host.capabilities", "Возможности и состояние сервера", "server", ["read"], (_, a) => o.Capabilities(a));
        b.Add<EmptyOperationInput, IReadOnlyList<SessionSnapshot>>("sessions.list", "Активные сессии", "sessions", ["read"], (_, a) => o.Sessions(a));
        b.Add<SessionOperationInput, SessionSnapshot>("sessions.get", "Состояние сессии", "sessions", ["read"], (i, a) => o.Session(a, i.SessionId));
        b.Add<CreateSessionCommand, SessionSnapshot>("sessions.start", "Распознать загруженный WAV", "sessions", ["control", "read"], (i, a) => o.CreateSession(a, i));
        b.AddAsync<SessionOperationInput, SessionSnapshot>("sessions.stop", "Остановить запись и обработать хвост", "sessions", ["control"], (i, a, _) => o.StopSessionAsync(a, i.SessionId));
        b.AddConfirmedAsync<SessionOperationInput, SessionSnapshot>("sessions.cancel", "Прервать сессию", "sessions", ["control"], (i, a, confirmed, _) => o.CancelSessionAsync(a, i.SessionId, confirmed));
        b.AddAsync<EmptyOperationInput, IReadOnlyList<AudioCaptureStatus>>("sources.list", "Источники и аудиоустройства сервера", "sources", ["read"], (_, a, t) => o.Capture(a, t));
        b.AddAsync<SourceOperationInput, AudioCapturePermission>("sources.permission", "Запросить разрешение на захват", "sources", ["control"], (i, a, t) => o.RequestCapturePermission(a, i.SourceId, t));
        b.AddAsync<CreateCaptureCommand, SessionSnapshot>("sources.start", "Начать запись с устройств сервера", "sources", ["control", "read"], (i, a, t) => o.StartCapture(a, i, t));
        b.Add<TranscriptOperationInput, TranscriptPage>("transcript.page", "Реплики сессии", "transcript", ["read"], (i, a) => o.Transcript(a, i.SessionId, i.Offset, i.Limit));
        b.Add<SegmentOperationInput, SegmentExcerpt>("transcript.excerpt", "Исходная реплика и её версия", "transcript", ["read"], (i, a) => o.Excerpt(a, i.SessionId, i.SegmentId, i.TextOffset, i.MaxCharacters));
        b.Add<PageOperationInput, CollectionPage<SessionSnapshot>>("archive.list", "Архив встреч", "archive", ["read"], (i, a) => o.Archive(a, i.Offset, i.Limit));
        b.Add<SearchOperationInput, CollectionPage<SearchHit>>("archive.search", "Поиск по встречам", "archive", ["read"], (i, a) => o.Search(a, i.Query, i.Offset, i.Limit));
        b.AddConfirmedAsync<SessionOperationInput, OperationAcknowledgement>("archive.delete", "Удалить встречу и сохранённое аудио", "archive", ["control"], async (i, a, confirmed, _) => { await o.DeleteMeeting(a, i.SessionId, confirmed); return new(); });
        b.Add<SessionOperationInput, IReadOnlyList<AudioTrackInfo>>("audio.list", "Сохранённые аудиодорожки", "files", ["read"], (i, a) => o.Audio(a, i.SessionId));
        b.Add<AnalysisCommand, JobSnapshot>("analysis.start", "Запустить итоговый анализ встречи", "analysis", ["control"], (i, a) => o.StartAnalysis(a, i), longRunning: true);
        b.Add<SessionOperationInput, AnalysisResult>("analysis.get", "Итоговый анализ встречи", "analysis", ["read"], (i, a) => o.Analysis(a, i.SessionId));
        b.Add<PageOperationInput, CollectionPage<JobSnapshot>>("jobs.list", "Фоновые задания", "jobs", ["read"], (i, a) => o.Jobs(a, i.Offset, i.Limit));
        b.Add<JobOperationInput, JobSnapshot>("jobs.get", "Состояние задания", "jobs", ["read"], (i, a) => o.Job(a, i.JobId));
        b.AddConfirmed<JobOperationInput, JobSnapshot>("jobs.cancel", "Отменить задание", "jobs", ["control"], (i, a, confirmed) => o.CancelJob(a, i.JobId, confirmed));
        b.Add<ArtifactsOperationInput, IReadOnlyList<DerivedArtifact>>("segments.artifacts", "Перевод и результаты обработки реплик", "transcript", ["read"], (i, a) => o.Artifacts(a, i.SessionId, i.Kind, i.Offset, i.Limit));
        b.Add<ArtifactSourcesOperationInput, IReadOnlyList<DerivedArtifact>>("segments.artifacts-by-source", "Результаты обработки выбранных версий реплик", "transcript", ["read"],
            (i, a) => o.ArtifactsForSources(a, i.SessionId, i.Kind, i.Sources));
        b.Add<SessionOperationInput, IReadOnlyList<ProcessorStatus>>("processors.status", "Состояние обработчиков реплик", "transcript", ["read"], (i, a) => o.Postprocessing(a, i.SessionId));
        b.AddAsync<RecognitionPreviewCommand, RecognitionPreviewResult>("preview.run", "Прогнать выбранный фрагмент с черновиком настроек", "preview", ["control", "configure"], (i, a, t) => o.PreviewAsync(a, i.ImportId, i.Options, t), longRunning: true);
        b.Add<RecognitionPreviewResult, ConfigurationSnapshot>("preview.save", "Сохранить успешный вариант подбора", "preview", ["configure"], (i, a) => o.SavePreview(a, i), revisionField: "options.baseRevision");
    }
}
