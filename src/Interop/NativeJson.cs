using System.Text.Json;
using System.Text.Json.Serialization;

namespace Sonatry.Native;

internal static class NativeJson
{
    internal static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    internal static T Read<T>(JsonElement value)
    {
        try { return value.Deserialize<T>(Options) ?? throw new NativeCallException("invalid_native_response", "The native library returned no result."); }
        catch (JsonException error) { throw new NativeCallException("invalid_native_response", "The native response does not match the SDK schema.", error); }
    }
}
