using System.Globalization;
using System.Text.Json;
using App.SqlContract.Catalog;

namespace App.SqlContract.Values;

/// <summary>
/// Values of a request in the types of the database. What does not fit is refused here, because SqlClient would cut it without a word.
/// </summary>
internal static class InputValues
{
    public static object? FromJson(JsonElement json, SqlType type, string field)
    {
        if (json.ValueKind == JsonValueKind.Null)
        {
            return null;
        }
        try
        {
            return type.Name switch
            {
                "tinyint" => json.GetByte(),
                "smallint" => json.GetInt16(),
                "int" => json.GetInt32(),
                "bigint" => json.GetInt64(),
                "decimal" or "numeric" => Fits(json.GetDecimal(), type, field),
                "bit" => json.GetBoolean(),
                _ => FromText(json.GetString()!, type, field),
            };
        }
        catch (Exception exception) when (exception is FormatException or InvalidOperationException)
        {
            throw Wrong(type, field);
        }
    }

    public static object FromText(string text, SqlType type, string field)
    {
        var culture = CultureInfo.InvariantCulture;
        try
        {
            return type.Name switch
            {
                "uniqueidentifier" => Guid.ParseExact(text, "D"),
                "date" => DateTime.ParseExact(text, "yyyy-MM-dd", culture),
                // Without a zone it is UTC, as in the database.
                "datetime2" => DateTimeOffset.Parse(text, culture, DateTimeStyles.AssumeUniversal).UtcDateTime,
                "datetimeoffset" => DateTimeOffset.Parse(text, culture, DateTimeStyles.AssumeUniversal),
                "tinyint" => byte.Parse(text, culture),
                "smallint" => short.Parse(text, culture),
                "int" => int.Parse(text, culture),
                "bigint" => long.Parse(text, culture),
                "decimal" or "numeric" => Fits(
                    decimal.Parse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, culture),
                    type,
                    field
                ),
                "bit" => bool.Parse(text),
                "binary" or "varbinary" or "timestamp" => Fits(Convert.FromBase64String(text), type, field),
                _ => Fits(text, type, field),
            };
        }
        catch (Exception exception) when (exception is FormatException or OverflowException)
        {
            throw Wrong(type, field);
        }
    }

    private static string Fits(string text, SqlType type, string field) =>
        type.Length < 0 || text.Length <= type.Length
            ? text
            : throw new InvalidRequestException(field, $"At most {type.Length} characters.");

    private static byte[] Fits(byte[] bytes, SqlType type, string field) =>
        type.Length < 0 || bytes.Length <= type.Length ? bytes : throw new InvalidRequestException(field, $"At most {type.Length} bytes.");

    private static decimal Fits(decimal value, SqlType type, string field)
    {
        if (decimal.Round(value, Math.Min((int)type.Scale, 28)) != value)
        {
            throw new InvalidRequestException(field, $"At most {type.Scale} decimal places.");
        }
        var digits = type.Precision - type.Scale;
        // More than 28 digits do not fit in decimal, so every value is small enough.
        return digits > 28 || Math.Abs(value) < Enumerable.Repeat(10m, digits).Aggregate(1m, (total, ten) => total * ten)
            ? value
            : throw new InvalidRequestException(field, $"At most {digits} digits before the decimal point.");
    }

    private static InvalidRequestException Wrong(SqlType type, string field) =>
        new(
            field,
            type.Name switch
            {
                "uniqueidentifier" => "Expected a UUID.",
                "date" => "Expected a date, such as 2027-01-31.",
                "datetime2" or "datetimeoffset" => "Expected a date and time, such as 2027-01-31T08:00:00Z.",
                "bit" => "Expected true or false.",
                "binary" or "varbinary" or "timestamp" => "Expected base64.",
                "nvarchar" or "varchar" or "nchar" or "char" => "Expected a text.",
                "decimal" or "numeric" => "Expected a number.",
                _ => "Expected a whole number in the range of this field.",
            }
        );
}
