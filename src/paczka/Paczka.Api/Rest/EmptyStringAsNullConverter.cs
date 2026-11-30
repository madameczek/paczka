using System.Text.Json;
using System.Text.Json.Serialization;

namespace Paczka.Api.Rest;

/// <summary>
/// Reads <c>""</c> (and whitespace) as <c>null</c>.
/// Forms (Angular) send empty strings for fields left empty; without this an empty optional e-mail would fail
/// <c>[EmailAddress]</c> although the field is optional.
/// Required fields still fail: <c>null</c> → <c>[Required]</c>.
/// </summary>
internal sealed class EmptyStringAsNullConverter : JsonConverter<string?>
{
    public override bool HandleNull => true;

    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.Null ? null : reader.GetString() is { } s && !string.IsNullOrWhiteSpace(s) ? s : null;

    public override void Write(Utf8JsonWriter writer, string? value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        if (value is null)
        {
            writer.WriteNullValue();
        }
        else
        {
            writer.WriteStringValue(value);
        }
    }
}
