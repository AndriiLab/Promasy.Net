using System.Text.Json;
using System.Text.Json.Serialization;

namespace Promasy.Modules.Core.Serialization;

/// <summary>
/// Writes dates as <c>yyyy-MM-dd</c>, or in the given format.
/// </summary>
public class DateOnlyConverter : JsonConverter<DateOnly>
{
    private readonly string serializationFormat;

    public DateOnlyConverter() : this(null)
    {
    }

    public DateOnlyConverter(string? serializationFormat)
    {
        this.serializationFormat = serializationFormat ?? "yyyy-MM-dd";
    }

    public override DateOnly Read(ref Utf8JsonReader reader,
        Type typeToConvert, JsonSerializerOptions options)
    {
        // other exceptions are not handled as a bad request
        return DateOnly.TryParse(reader.GetString(), out var value)
            ? value
            : throw new JsonException("The value is not a date.");
    }

    public override void Write(Utf8JsonWriter writer, DateOnly value,
        JsonSerializerOptions options)
        => writer.WriteStringValue(value.ToString(serializationFormat));
}