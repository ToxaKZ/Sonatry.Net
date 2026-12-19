using Sonatry.Configuration;

namespace Sonatry.Api;

public sealed record RecognitionPreviewCommand(Guid ImportId, RecognitionPreviewOptions Options);
