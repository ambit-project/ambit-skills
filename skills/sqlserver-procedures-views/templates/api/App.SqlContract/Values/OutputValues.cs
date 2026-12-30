using System.Globalization;
using System.Text.Json;
using App.SqlContract.Catalog;
using Microsoft.Data.SqlClient;

namespace App.SqlContract.Values;

internal static class OutputValues
{
    public static void WriteRow(Utf8JsonWriter json, SqlDataReader row, ContractObject source)
    {
        json.WriteStartObject();
        for (var index = 0; index < source.Columns.Count; index++)
        {
            json.WritePropertyName(source.Columns[index].JsonName);
            Write(json, row.GetValue(index), source.Columns[index].Type);
        }
        json.WriteEndObject();
    }

    public static void Write(Utf8JsonWriter json, object? value, SqlType type)
    {
        switch (value)
        {
            case null or DBNull:
                json.WriteNullValue();
                break;
            case string text:
                json.WriteStringValue(text);
                break;
            case Guid id:
                json.WriteStringValue(id);
                break;
            case DateTime day when type.Name == "date":
                json.WriteStringValue(day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                break;
            case DateTime moment:
                // The database has UTC, and without this the browser would take it for its own time.
                json.WriteStringValue(DateTime.SpecifyKind(moment, DateTimeKind.Utc));
                break;
            case DateTimeOffset moment:
                json.WriteStringValue(moment);
                break;
            case decimal number:
                json.WriteNumberValue(number);
                break;
            case byte or short or int or long:
                json.WriteNumberValue(Convert.ToInt64(value, CultureInfo.InvariantCulture));
                break;
            case bool yes:
                json.WriteBooleanValue(yes);
                break;
            case byte[] bytes:
                json.WriteBase64StringValue(bytes);
                break;
            default:
                throw new NotSupportedException($"{value.GetType()} for {type.Name}");
        }
    }
}
