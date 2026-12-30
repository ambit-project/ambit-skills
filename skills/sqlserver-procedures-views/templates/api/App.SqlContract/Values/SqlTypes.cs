using System.Data;
using System.Text.Json.Nodes;
using App.SqlContract.Catalog;
using Microsoft.Data.SqlClient;
using Microsoft.Data.SqlClient.Server;

namespace App.SqlContract.Values;

/// <summary>Which types can be in the API, and what they are there.</summary>
internal static class SqlTypes
{
    private sealed record Known(SqlDbType DbType, string JsonType, string? Format = null);

    // Not here on purpose: float, real, money and datetime. They lose digits or do not know their time zone.
    private static readonly Dictionary<string, Known> Types = new()
    {
        ["uniqueidentifier"] = new(SqlDbType.UniqueIdentifier, "string", "uuid"),
        ["nvarchar"] = new(SqlDbType.NVarChar, "string"),
        ["varchar"] = new(SqlDbType.VarChar, "string"),
        ["nchar"] = new(SqlDbType.NChar, "string"),
        ["char"] = new(SqlDbType.Char, "string"),
        ["date"] = new(SqlDbType.Date, "string", "date"),
        ["datetime2"] = new(SqlDbType.DateTime2, "string", "date-time"),
        ["datetimeoffset"] = new(SqlDbType.DateTimeOffset, "string", "date-time"),
        ["decimal"] = new(SqlDbType.Decimal, "number"),
        ["numeric"] = new(SqlDbType.Decimal, "number"),
        ["tinyint"] = new(SqlDbType.TinyInt, "integer", "int32"),
        ["smallint"] = new(SqlDbType.SmallInt, "integer", "int32"),
        ["int"] = new(SqlDbType.Int, "integer", "int32"),
        ["bigint"] = new(SqlDbType.BigInt, "integer", "int64"),
        ["bit"] = new(SqlDbType.Bit, "boolean"),
        ["binary"] = new(SqlDbType.Binary, "string", "byte"),
        ["varbinary"] = new(SqlDbType.VarBinary, "string", "byte"),
        // This is how the catalog calls rowversion.
        ["timestamp"] = new(SqlDbType.Binary, "string", "byte"),
    };

    public static bool IsKnown(SqlType type) => Types.ContainsKey(type.Name);

    public static bool IsText(SqlType type) => type.Name is "nvarchar" or "varchar" or "nchar" or "char";

    public static bool IsBinary(SqlType type) => type.Name is "binary" or "varbinary" or "timestamp";

    public static bool IsDecimal(SqlType type) => type.Name is "decimal" or "numeric";

    /// <summary>A long text is not something to compare as a whole.</summary>
    public static bool CanBeEqual(SqlType type) =>
        type.Name is "uniqueidentifier" or "bit" or "date" or "tinyint" or "smallint" or "int" or "bigint"
        || (IsText(type) && type.Length is > 0 and <= 100);

    public static bool CanBeInRange(SqlType type) =>
        type.Name is "date" or "datetime2" or "datetimeoffset" or "int" or "bigint" || IsDecimal(type);

    public static bool CanBeSorted(SqlType type) => !IsBinary(type) && !(IsText(type) && type.Length < 0);

    public static SqlParameter Parameter(string name, SqlType type, object? value, ParameterDirection direction = ParameterDirection.Input)
    {
        var parameter = new SqlParameter("@" + name, Types[type.Name].DbType) { Direction = direction, Value = value ?? DBNull.Value };
        if (IsText(type) || IsBinary(type))
        {
            parameter.Size = type.Length;
        }
        else if (IsDecimal(type))
        {
            parameter.Precision = type.Precision;
            parameter.Scale = type.Scale;
        }
        else if (type.Name is "datetime2" or "datetimeoffset")
        {
            parameter.Scale = type.Scale;
        }
        return parameter;
    }

    /// <summary>A column of a table type, for a parameter with many rows.</summary>
    public static SqlMetaData Column(ContractColumn column)
    {
        var (name, type) = (column.Name, column.Type);
        var dbType = Types[type.Name].DbType;
        return IsText(type) || IsBinary(type) ? new(name, dbType, type.Length)
            : IsDecimal(type) || type.Name is "datetime2" or "datetimeoffset" ? new(name, dbType, type.Precision, type.Scale)
            : new(name, dbType);
    }

    public static JsonObject Schema(SqlType type, bool nullable = false)
    {
        var known = Types[type.Name];
        var schema = new JsonObject { ["type"] = nullable ? new JsonArray(known.JsonType, "null") : known.JsonType };
        if (known.Format is { } format)
        {
            schema["format"] = format;
        }
        if (IsText(type) && type.Length > 0)
        {
            schema["maxLength"] = type.Length;
        }
        return schema;
    }
}
