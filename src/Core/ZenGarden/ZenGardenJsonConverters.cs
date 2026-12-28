using System;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PVZGodotZP.Core.ZenGarden;

// The profile database uses PropertyNameCaseInsensitive JSON and has historically tolerated
// early bool-vs-int fields. These small converters keep a single malformed Zen scalar from
// making the whole roster unreadable. They only affect Zen Garden members. Unknown enum
// values/names become an out-of-range sentinel so the validator can reject the record instead
// of silently accepting it as enum value 0 (Main / Normal).

public sealed class ZenLenientBoolJsonConverter : JsonConverter<bool>
{
    public override bool Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.True: return true;
            case JsonTokenType.False: return false;
            case JsonTokenType.Number: return reader.TryGetInt64(out var number) && number != 0;
            case JsonTokenType.String:
                var text = reader.GetString()?.Trim();
                if (bool.TryParse(text, out var parsed)) return parsed;
                return long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var numeric) && numeric != 0;
            case JsonTokenType.Null: return false;
            default: return false;
        }
    }

    public override void Write(Utf8JsonWriter writer, bool value, JsonSerializerOptions options) => writer.WriteBooleanValue(value);
}

public sealed class ZenLenientInt32JsonConverter : JsonConverter<int>
{
    public override int Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Number: return reader.TryGetInt32(out var number) ? number : 0;
            case JsonTokenType.True: return 1;
            case JsonTokenType.False:
            case JsonTokenType.Null: return 0;
            case JsonTokenType.String:
                var text = reader.GetString()?.Trim();
                if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)) return parsed;
                if (bool.TryParse(text, out var flag)) return flag ? 1 : 0;
                return 0;
            default: return 0;
        }
    }

    public override void Write(Utf8JsonWriter writer, int value, JsonSerializerOptions options) => writer.WriteNumberValue(value);
}

public sealed class ZenLenientInt64JsonConverter : JsonConverter<long>
{
    public override long Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Number: return reader.TryGetInt64(out var number) ? number : 0;
            case JsonTokenType.True: return 1;
            case JsonTokenType.False:
            case JsonTokenType.Null: return 0;
            case JsonTokenType.String:
                var text = reader.GetString()?.Trim();
                if (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)) return parsed;
                if (bool.TryParse(text, out var flag)) return flag ? 1 : 0;
                return 0;
            default: return 0;
        }
    }

    public override void Write(Utf8JsonWriter writer, long value, JsonSerializerOptions options) => writer.WriteNumberValue(value);
}

public sealed class ZenEnumJsonConverter<TEnum> : JsonConverter<TEnum> where TEnum : struct, Enum
{
    public override TEnum Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            var text = reader.GetString();
            if (!string.IsNullOrWhiteSpace(text) && Enum.TryParse<TEnum>(text.Trim(), ignoreCase: true, out var named) && Enum.IsDefined(named))
                return named;
            return (TEnum)Enum.ToObject(typeof(TEnum), -1);
        }
        int raw;
        if (reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out var number)) raw = number;
        else if (reader.TokenType == JsonTokenType.True) raw = 1;
        else if (reader.TokenType == JsonTokenType.False || reader.TokenType == JsonTokenType.Null) raw = 0;
        else raw = -1;
        return (TEnum)Enum.ToObject(typeof(TEnum), raw);
    }

    public override void Write(Utf8JsonWriter writer, TEnum value, JsonSerializerOptions options) =>
        writer.WriteNumberValue(Convert.ToInt32(value, CultureInfo.InvariantCulture));
}
