using Microsoft.Data.SqlClient;

namespace App.SqlContract.Catalog;

internal sealed record RawObject(int Id, string Name, string Type, string? Definition, bool GoodSettings);

internal sealed record RawParameter(int ObjectId, string Name, SqlType Type, bool IsOutput, string? TableType);

internal sealed record RawCatalog(
    bool SchemaExists,
    IReadOnlyList<RawObject> Objects,
    ILookup<int, ContractColumn> Columns,
    ILookup<int, RawParameter> Parameters,
    ILookup<string, ContractColumn> TableTypes
);

/// <summary>What SQL Server says about one schema, in one round trip.</summary>
internal static class CatalogReader
{
    private const string Sql = """
        select schema_id(@schema);

        select o.object_id, o.name, rtrim(o.type), m.definition,
               cast(coalesce(m.uses_ansi_nulls & m.uses_quoted_identifier, 1) as bit)
        from sys.objects as o
        left join sys.sql_modules as m on m.object_id = o.object_id
        where o.schema_id = schema_id(@schema) and o.type in ('V', 'P', 'IF', 'TF', 'FN')
        order by o.name;

        select c.object_id, c.name, coalesce(type_name(c.system_type_id), 'unknown'), c.max_length, c.precision, c.scale, c.is_nullable
        from sys.columns as c
        join sys.objects as o on o.object_id = c.object_id
        where o.schema_id = schema_id(@schema) and o.type in ('V', 'IF')
        order by c.object_id, c.column_id;

        select p.object_id, stuff(p.name, 1, 1, ''), coalesce(type_name(p.system_type_id), 'unknown'), p.max_length, p.precision, p.scale,
               p.is_output, case when t.is_table_type = 1 then concat(quotename(schema_name(t.schema_id)), '.', quotename(t.name)) end
        from sys.parameters as p
        join sys.objects as o on o.object_id = p.object_id
        join sys.types as t on t.user_type_id = p.user_type_id
        where o.schema_id = schema_id(@schema) and o.type in ('P', 'IF') and p.parameter_id > 0
        order by p.object_id, p.parameter_id;

        select concat(quotename(schema_name(t.schema_id)), '.', quotename(t.name)), c.name, coalesce(type_name(c.system_type_id), 'unknown'),
               c.max_length, c.precision, c.scale, c.is_nullable
        from sys.table_types as t
        join sys.columns as c on c.object_id = t.type_table_object_id
        order by t.user_type_id, c.column_id;
        """;

    public static async Task<RawCatalog> ReadAsync(SqlConnection connection, string schema, CancellationToken cancellationToken)
    {
        await using var command = new SqlCommand(Sql, connection);
        command.Parameters.AddWithValue("@schema", schema);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        await reader.ReadAsync(cancellationToken);
        var exists = !reader.IsDBNull(0);
        var objects = await RowsAsync(
            reader,
            row => new RawObject(row.GetInt32(0), row.GetString(1), row.GetString(2), Text(row, 3), row.GetBoolean(4)),
            cancellationToken
        );
        var columns = await RowsAsync(reader, row => (Id: row.GetInt32(0), Column: Column(row, 1)), cancellationToken);
        var parameters = await RowsAsync(
            reader,
            row => new RawParameter(row.GetInt32(0), row.GetString(1), Type(row, 2), row.GetBoolean(6), Text(row, 7)),
            cancellationToken
        );
        var tableTypes = await RowsAsync(reader, row => (Name: row.GetString(0), Column: Column(row, 1)), cancellationToken);

        return new RawCatalog(
            exists,
            objects,
            columns.ToLookup(row => row.Id, row => row.Column),
            parameters.ToLookup(row => row.ObjectId),
            tableTypes.ToLookup(row => row.Name, row => row.Column)
        );
    }

    private static async Task<List<T>> RowsAsync<T>(SqlDataReader reader, Func<SqlDataReader, T> read, CancellationToken cancellationToken)
    {
        await reader.NextResultAsync(cancellationToken);
        var rows = new List<T>();
        while (await reader.ReadAsync(cancellationToken))
        {
            rows.Add(read(reader));
        }
        return rows;
    }

    private static string? Text(SqlDataReader row, int index) => row.IsDBNull(index) ? null : row.GetString(index);

    private static ContractColumn Column(SqlDataReader row, int first) =>
        new(row.GetString(first), Type(row, first + 1), row.GetBoolean(first + 5));

    private static SqlType Type(SqlDataReader row, int first)
    {
        var name = row.GetString(first);
        int bytes = row.GetInt16(first + 1);
        var length = bytes > 0 && name is "nvarchar" or "nchar" ? bytes / 2 : bytes;
        return new(name, bytes < 0 ? -1 : length, row.GetByte(first + 2), row.GetByte(first + 3));
    }
}
