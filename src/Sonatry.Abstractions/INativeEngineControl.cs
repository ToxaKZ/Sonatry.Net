using System.Text.Json;
using System.Text.Json.Nodes;

namespace Sonatry;

public interface INativeEngineControl
{
    JsonElement Invoke(string operation, JsonObject? parameters = null);
}
