namespace Sonatry.Application;

public sealed class BackgroundJobService : IAsyncDisposable
{
    public const int MaximumActiveJobs = 4;
    public const int MaximumHistory = 128;
    private readonly object sync = new();
    private readonly IJobStore? store;
    private readonly Func<Exception, Guid, JobFailure> mapFailure;
    private Dictionary<Guid, JobSnapshot> jobs;
    private readonly Dictionary<Guid, CancellationTokenSource> cancellation = [];
    private readonly List<Task> tasks = [];
    private readonly CancellationTokenSource shutdown = new();
    private Task? disposal;

    public BackgroundJobService(IJobStore? store = null, Func<Exception, Guid, JobFailure>? mapFailure = null)
    {
        this.store = store;
        this.mapFailure = mapFailure ?? Failure;
        try
        {
            jobs = store?.Read().ToDictionary() ?? [];
            var recovered = false;
            foreach (var (id, job) in jobs.ToArray())
            {
                if (!IsActive(job)) continue;
                jobs[id] = job with
                {
                    Status = "interrupted", FinishedAt = DateTimeOffset.UtcNow,
                    Error = new("host_interrupted", "Host stopped before this job completed; no automatic retry was made.", id.ToString())
                };
                recovered = true;
            }
            if (recovered) Save();
        }
        catch
        {
            (store as IDisposable)?.Dispose();
            shutdown.Dispose();
            throw;
        }
    }

    public bool Busy { get { lock (sync) return jobs.Values.Any(IsActive); } }

    public JobSnapshot Start(Guid sessionId, string kind, Func<CancellationToken, Task<Guid?>> run)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(kind);
        ArgumentNullException.ThrowIfNull(run);
        lock (sync)
        {
            ObjectDisposedException.ThrowIf(disposal is not null, this);
            if (jobs.Values.Count(IsActive) >= MaximumActiveJobs)
                throw new SonatryException("job_limit", "At most four jobs may be pending/running.");
            var updated = new Dictionary<Guid, JobSnapshot>(jobs);
            while (updated.Count >= MaximumHistory)
            {
                var oldest = updated.Values.Where(job => !IsActive(job)).OrderBy(job => job.CreatedAt).ThenBy(job => job.Id).FirstOrDefault();
                if (oldest is null) throw new SonatryException("job_limit", "Job window is full.");
                updated.Remove(oldest.Id);
            }
            var job = new JobSnapshot(Guid.NewGuid(), sessionId, kind, "pending", DateTimeOffset.UtcNow);
            updated.Add(job.Id, job);
            // Persist acceptance before starting work; a failed write must not leave a pending job.
            store?.Write(updated);
            var source = CancellationTokenSource.CreateLinkedTokenSource(shutdown.Token);
            jobs = updated;
            cancellation.Add(job.Id, source);
            tasks.RemoveAll(task => task.IsCompleted);
            tasks.Add(Task.Run(() => RunAsync(job, run, source)));
            return job;
        }
    }

    public JobSnapshot Get(Guid id)
    {
        lock (sync) return jobs.GetValueOrDefault(id) ?? throw new SonatryException("not_found", "Job not found.");
    }

    public IReadOnlyList<JobSnapshot> List(int offset = 0, int limit = 50)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        if (limit is < 1 or > MaximumHistory) throw new ArgumentOutOfRangeException(nameof(limit));
        lock (sync) return jobs.Values.OrderByDescending(job => job.CreatedAt).ThenBy(job => job.Id).Skip(offset).Take(limit).ToArray();
    }

    public JobSnapshot Cancel(Guid id)
    {
        lock (sync)
        {
            var job = Get(id);
            if (cancellation.TryGetValue(id, out var source)) source.Cancel();
            return job;
        }
    }

    private async Task RunAsync(JobSnapshot job, Func<CancellationToken, Task<Guid?>> run, CancellationTokenSource source)
    {
        try
        {
            source.Token.ThrowIfCancellationRequested();
            Update(job with { Status = "running" });
            var artifactId = await run(source.Token);
            Update(job with { Status = "completed", FinishedAt = DateTimeOffset.UtcNow, ArtifactId = artifactId });
        }
        catch (OperationCanceledException) when (source.IsCancellationRequested)
        {
            Update(job with { Status = "canceled", FinishedAt = DateTimeOffset.UtcNow });
        }
        catch (Exception error)
        {
            Update(job with { Status = "failed", FinishedAt = DateTimeOffset.UtcNow, Error = mapFailure(error, job.Id) });
        }
        finally
        {
            lock (sync) cancellation.Remove(job.Id);
            source.Dispose();
        }
    }

    private static bool IsActive(JobSnapshot job) => job.Status is "pending" or "running";

    private static JobFailure Failure(Exception error, Guid id) => error is SonatryException domain
        ? new(domain.Code, domain.Message, id.ToString())
        : new("job_failed", "The job could not complete. Use the correlation ID for diagnostics.", id.ToString());

    private void Update(JobSnapshot job)
    {
        lock (sync)
        {
            jobs[job.Id] = job;
            Save();
        }
    }

    private void Save() => store?.Write(jobs);

    public ValueTask DisposeAsync()
    {
        lock (sync)
        {
            disposal ??= Task.Run(ShutdownAsync);
            return new(disposal);
        }
    }

    private async Task ShutdownAsync()
    {
        try
        {
            try { await shutdown.CancelAsync(); }
            finally
            {
                Task[] running;
                lock (sync) running = tasks.ToArray();
                await Task.WhenAll(running);
            }
        }
        finally
        {
            shutdown.Dispose();
            (store as IDisposable)?.Dispose();
        }
    }
}
