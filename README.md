# Sonatry.Net

[Sonatry](https://github.com/ToxaKZ/Sonatry#readme) / [Build and verify](#build-and-verify) · [Embedded example](samples/Sonatry.Embedded) · [MIT](LICENSE)

Use [Sonatry.Core](https://github.com/ToxaKZ/Sonatry.Core) and
[Sonatry.Data](https://github.com/ToxaKZ/Sonatry.Data) from .NET 10.
The SDK loads the Rust libraries through their C ABI. The C# project
[`src/Sonatry.Core`](src/Sonatry.Core) manages sessions for the optional application host.
The current development version is `0.2.0-alpha.1`, ABI 1. The tested native target
is macOS ARM64.

| Package | Purpose |
| --- | --- |
| `Sonatry.Net` | Embed the modular audio engine and own its sessions. |
| `Sonatry.Data.Net` | Embed storage, revisioned text, artifacts, FTS5 search and PCM range reads. |
| `Sonatry.Net.Host` | Compose a local application runtime, plugins, configuration, replay and shared services. |

The two native bindings can be used independently and do not reference Host.
`Sonatry.Net.Host` owns the common .NET application layer; Server and desktop
applications consume that same host. The host starts no HTTP listener and has
no dependency on Notes, Terminal.Gui, ASP.NET, Avalonia or a provider SDK. Models,
storage adapters and optional application plugins are supplied by the caller.

## Native module adapters

These optional projects live alongside the SDK and host in `src/`:

| Package | Purpose |
| --- | --- |
| `Sonatry.Asr.Whisper` | Configure and register native Whisper recognition. |
| `Sonatry.Asr.Parakeet` | Configure and register native Parakeet recognition. |
| `Sonatry.Asr.Qwen3` | Run local Qwen3-ASR on speech segments using a sherpa-onnx export. |
| `Sonatry.Asr.NemoStreaming` | Stream PCM directly into a split NeMo transducer export. |
| `Sonatry.Asr.WhisperTransformers` | Run a local Whisper Safetensors checkpoint with its tokenizer. |
| `Sonatry.Audio.Segmentation` | Configure fixed windows and energy VAD. |
| `Sonatry.Audio.Silero` | Configure native Silero VAD. |
| `Sonatry.Audio.MacOS` | Discover capture devices, request access and register native capture sources. |
| `Sonatry.Audio.Wav` | Register native WAV input and provide WAV validation and excerpts. |
| `Sonatry.Audio.Meter` | Register native signal measurements and their panel data. |
| `Sonatry.Storage.Sqlite` | Adapt the native Data store to the application archive and artifact contracts. |

The adapters keep their existing assembly names, namespaces and public APIs.
They depend on the neutral .NET contracts and register processing in native Core;
`Sonatry.Net` and `Sonatry.Data.Net` do not reference them. Applications choose
which adapters to include in their plugin catalog. Managed analysis, LLM providers,
Notes, automation and the shared `Sonatry.Composition` catalog live in the separate
`Sonatry.Plugins` repository. Server and NoteTaker consume that same composition.

Parakeet, Silero, Qwen3 and NeMo use the `org.k2fsa.sherpa.onnx` 2.0.3 runtime assets.
Create a recognizer instance from the shared catalog and select it in a profile.
For NeMo, connect the source's `audio.frame` to the recognizer in an explicit
graph and select its `transcript.segment` output. For Whisper Transformers, set
`SONATRY_WHISPER_TRANSFORMERS_PYTHON` on the host and point the instance's
`modelDirectory` setting to the local checkpoint.
The macOS capture helper remains an explicitly supplied executable or app bundle;
moving its .NET adapter does not install or start the helper.

## Embed Core

```csharp
using Sonatry.Net;

await using var engine = CoreEngine.Create(new EngineConfiguration(
    new Dictionary<string, CorePlugin>
    {
        ["wav"] = new("wav", new()),
        ["fixed"] = new("fixed", new()),
        ["whisper"] = new("whisper", new() { ["modelPath"] = "/models/ggml-base.bin" })
    }));
await using var session = engine.CreateSession(new(
    "Recording", new("local", "whisper", Language: "ru", ChunkSeconds: 30),
    [new("audio", "wav", "/audio/recording.wav")]));
var transcript = await session.RunAsync();
```

Whisper is a configured native module. Select another registered module with
`RecognizerId`; use `ModuleLibraries` to load compatible external native modules.
The graph belongs to the session profile, with optional per-track overrides.
`Modules()` reads enabled native module descriptions and parameter schemas.

`CreateSession` creates a session without starting it. `RunAsync(token)` starts
and waits; cancelling that token cancels this session. `WaitAsync(token)` and
`EventsAsync(token)` only cancel their own wait/subscription. `StopAsync` drains
the source; `CancelAsync` interrupts processing. Closing one session leaves its
siblings running.

The `pcm` source accepts `WriteAudioFrame`/`WriteAudioFrameAsync`;
`CompleteInput(trackId)` sends EOF. For named audio outputs, `ReadAudioFrame`
fills a caller-owned float buffer and returns metadata with the valid sample
count. Drain these bounded output queues while processing; overflow is an
explicit `audio_output_overrun` error.

`ReadEvents(after)` uses a sequence cursor. A `replay_unavailable` error requires
rehydrating from `Transcript()` before reconnecting. Engine, session and store
objects support `using` and `await using`; repeated disposal joins the same cleanup.

## Embed Data

```csharp
using Sonatry.Data.Net;

using var data = DataStore.Open("archive.db");
var id = Guid.NewGuid();
data.PutSession(new(id, "Meeting"));
data.ImportAudio(id, "audio", "/audio/recording.wav");
data.Commit(new()
{
    Segments = [new(new(Guid.NewGuid(), id, "audio", 0, 1_000_000,
        "Распознанная реплика", "ru"), ExpectedRevision: 0)]
});
var matches = data.Search("реплика");
```

`Commit` atomically writes segment revisions, derived artifacts and generic
application documents. Source references identify exact segment revisions.
Revision conflicts roll back the entire batch. `ReadAudio` fills a caller-owned
PCM16 buffer for a committed frame range; audio is never encoded as JSON/base64.
Data rejects incompatible databases without changing their schema.
`Invoke` exposes native plugin operations using their JSON contracts.

Synchronous calls may perform native work or storage IO. Run them away from the
UI thread. Long-running session waits and cleanup have asynchronous methods.

## Optional application host

The host uses the following projects in this repository — `Sonatry.Abstractions`,
`Sonatry.Core` (the .NET native facade), `Sonatry.Application`,
`Sonatry.Configuration`, `Sonatry.Presentation.Abstractions`,
`Sonatry.Api.Contracts` and `Sonatry.Net.Host`. These projects do not reference
`Sonatry.Server` or UI frameworks.

`HostRuntime.Create(configuration, path, catalog)` creates one embedded engine
and uses the explicit `PluginCatalog`. `HostControlService` owns that runtime and the shared application catalog:
plugin instances/settings, profiles/graphs, replay, sessions, Notes capabilities,
background jobs and panels. Server and local UI adapters delegate to this same
control boundary. It retains one active runtime and creates a replacement only
for an explicit idle reload.

```csharp
using Sonatry.Net.Host;
using Sonatry.Configuration;

// settings and catalog are supplied by the application.
HostRuntime Create(HostConfiguration config) =>
    HostRuntime.Create(config, settings.Path, catalog);
await using var control = new HostControlService(Create(settings.Load()), settings, Create);
var operations = control.Operations.List(["read", "control", "configure"]);
var inputId = control.RegisterInput("/audio/recording.wav");
// Invoke a described operation, or use control.Actions and control.Use(...).
```

`Operations.InvokeAsync` applies the shared permission, confirmation and revision
rules. `Use`/`UseAsync` provide access to the current runtime for subscriptions;
callers should rebind subscriptions after a reload. The control service owns
cleanup, so callers do not separately dispose its injected runtime. Notes remains
an optional addon through the neutral `IMeetingNotes` contract. Server transports
and managed file transfer policy live in the separate Server repository.

## Build and verify

Development checkouts place `Sonatry.Core`, `Sonatry.Data` and this repository
beside one another. Follow the [native build steps](https://github.com/ToxaKZ/Sonatry#open-the-desktop-app) for Core and Data. Set
`SONATRY_CORE_LIBRARY` and `SONATRY_DATA_LIBRARY` to their full paths.

```sh
dotnet restore Sonatry.Net.slnx --locked-mode
dotnet build Sonatry.Net.slnx -c Release --no-restore
# Check local storage without a model, then exercise both SDKs with Whisper.
dotnet run --project tests/Sonatry.Net.Verification -c Release --no-build
dotnet run --project tests/Sonatry.Net.Verification -c Release -- \
  /tmp/fresh-sdk-check /audio/jfk.wav /models/ggml-base.bin
dotnet run --project samples/Sonatry.Embedded -c Release -- \
  /models/ggml-base.bin /audio/recording.wav /tmp/new-archive.db
```

The verification runner always checks Data; passing WAV/model arguments also
checks real Whisper, two sessions, isolated cancellation and ordered events. Use
a new output directory for each run. The embedded sample stores the actual
transcript and audio without an HTTP listener.

## Local NuGet packages

Pack each SDK with the native library for the intended RID:

```sh
dotnet pack src/Sonatry.Net -c Release -o /tmp/sonatry-packages \
  -p:SonatryCoreNativePath=/native/libsonatry_core.dylib -p:SonatryNativeRid=osx-arm64
dotnet pack src/Sonatry.Data.Net -c Release -o /tmp/sonatry-packages \
  -p:SonatryDataNativePath=/native/libsonatry_data.dylib -p:SonatryNativeRid=osx-arm64
```

The resulting packages carry `runtimes/osx-arm64/native` assets. A consumer can
reference them through a local NuGet feed without repository/project references
or library-path environment variables. Packing without native paths produces
bindings that require an explicitly supplied native library.

Native libraries remain mapped for the life of the process because they own
runtime threads. Disposing engine/store handles releases their resources;
replacing a loaded native library requires restarting the process.

MIT. Packages have not been published.
