using Sonatry.Api;

namespace Sonatry.Net.Host;

public sealed record PanelActionOperationInput(string PanelId, PanelActionCommand Command);
