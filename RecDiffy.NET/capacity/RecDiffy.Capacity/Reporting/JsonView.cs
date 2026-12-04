using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RecDiffy.Capacity;

internal static class JsonView
{
    public static JsonDocument Parse(string json) => JsonDocument.Parse(json);

    public static JsonElement Field(JsonElement element, string name) => element.GetProperty(name);

    public static string Text(JsonElement element, string name) => element.GetProperty(name).GetString() ?? "";

    public static string? OptionalText(JsonElement element, string name) =>
        element.GetProperty(name).ValueKind is JsonValueKind.Null ? null : element.GetProperty(name).GetString();

    public static double Number(JsonElement element, string name) => element.GetProperty(name).GetDouble();

    public static long Integer(JsonElement element, string name) => element.GetProperty(name).GetInt64();

    public static bool? OptionalBool(JsonElement element, string name) =>
        element.GetProperty(name).ValueKind is JsonValueKind.Null ? null : element.GetProperty(name).GetBoolean();

    public static IReadOnlyList<JsonElement> Items(JsonElement element) => [.. element.EnumerateArray()];
}
