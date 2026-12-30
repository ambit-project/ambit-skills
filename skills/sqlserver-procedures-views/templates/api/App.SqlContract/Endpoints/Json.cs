using System.Buffers;
using System.Text.Json;
using App.SqlContract.Catalog;
using App.SqlContract.Values;
using Microsoft.Data.SqlClient;

namespace App.SqlContract.Endpoints;

internal static class Json
{
    public static byte[] Write(Action<Utf8JsonWriter> write)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var json = new Utf8JsonWriter(buffer))
        {
            write(json);
        }
        return buffer.WrittenSpan.ToArray();
    }

    public static byte[] Row(SqlDataReader reader, ContractObject source) => Write(json => OutputValues.WriteRow(json, reader, source));

    /// <summary>{ "items": […], "hasMore": … }. The command asks for one row more than the limit.</summary>
    public static async Task<Answer> RowsAsync(SqlCommand command, ContractObject source, int limit, CancellationToken cancellationToken)
    {
        var buffer = new ArrayBufferWriter<byte>();
        await using (var json = new Utf8JsonWriter(buffer))
        {
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            json.WriteStartObject();
            json.WriteStartArray("items");
            var count = 0;
            while (await reader.ReadAsync(cancellationToken) && ++count <= limit)
            {
                OutputValues.WriteRow(json, reader, source);
            }
            json.WriteEndArray();
            json.WriteBoolean("hasMore", count > limit);
            json.WriteEndObject();
        }
        return new(200, buffer.WrittenSpan.ToArray());
    }

    public static string Columns(ContractObject source) => string.Join(", ", source.Columns.Select(column => Naming.Quote(column.Name)));
}
