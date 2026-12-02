using System.Text.Json;
using System.Text.Json.Nodes;

namespace Alad;

internal static class Json
{
    public static string? Str(JsonObject? m, params string[] keys)
    {
        if (m is null) return null;
        foreach (var k in keys)
        {
            if (m[k] is JsonValue v && v.GetValueKind() == JsonValueKind.String)
            {
                var s = v.GetValue<string>();
                if (s.Length > 0) return s;
            }
        }
        return null;
    }

    public static decimal Num(JsonObject? m, params string[] keys)
    {
        if (m is null) return 0m;
        foreach (var k in keys)
        {
            if (m[k] is JsonValue v && v.GetValueKind() == JsonValueKind.Number)
            {
                return v.GetValue<decimal>();
            }
        }
        return 0m;
    }

    public static bool True(JsonObject? m, string key) =>
        m?[key] is JsonValue v && v.GetValueKind() == JsonValueKind.True;

    public static JsonObject Obj(JsonObject? m, params string[] keys)
    {
        if (m is not null)
        {
            foreach (var k in keys)
            {
                if (m[k] is JsonObject o) return o;
            }
        }
        return new JsonObject();
    }
}
