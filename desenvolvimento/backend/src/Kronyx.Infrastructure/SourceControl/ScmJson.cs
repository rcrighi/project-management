using System.Globalization;
using System.Text.Json;

namespace Kronyx.Infrastructure.SourceControl;

/// <summary>Leitura tolerante de JSON das APIs dos serviços de código: campo ausente ou de outro tipo vira nulo.</summary>
internal static class ScmJson
{
    public static string? Str(JsonElement? e, string name)
        => e is { ValueKind: JsonValueKind.Object } o && o.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    public static JsonElement? Obj(JsonElement? e, string name)
        => e is { ValueKind: JsonValueKind.Object } o && o.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Object ? v : null;

    /// <summary>Primeiro item da lista <paramref name="name"/> de um objeto.</summary>
    public static JsonElement? First(JsonElement? e, string name)
        => e is { ValueKind: JsonValueKind.Object } o && o.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Array && v.GetArrayLength() > 0 ? v[0] : null;

    public static DateTime Date(JsonElement? e, string name)
        => DateTimeOffset.TryParse(Str(e, name), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var d) ? d.UtcDateTime : DateTime.MinValue;
}
