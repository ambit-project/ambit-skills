using App.SqlContract.Values;

namespace App.SqlContract.Catalog;

/// <summary>?ownerId=, ?createdAtFrom= (this or later) and ?createdAtTo= (before this).</summary>
internal sealed record ListFilter(string Key, ContractColumn Column, string Operator)
{
    public static readonly string[] Reserved = ["page", "pageSize", "sort", "desc"];

    public static IEnumerable<ListFilter> Of(ContractObject view)
    {
        foreach (var column in view.Columns)
        {
            if (SqlTypes.CanBeEqual(column.Type))
            {
                yield return new(column.JsonName, column, "=");
            }
            if (SqlTypes.CanBeInRange(column.Type))
            {
                yield return new(column.JsonName + "From", column, ">=");
                yield return new(column.JsonName + "To", column, "<");
            }
        }
    }
}
