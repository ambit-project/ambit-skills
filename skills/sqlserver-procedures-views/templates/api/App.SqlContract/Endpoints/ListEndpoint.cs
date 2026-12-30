using System.Data;
using App.SqlContract.Catalog;
using App.SqlContract.Values;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;

namespace App.SqlContract.Endpoints;

/// <summary>A view with filters, sorting and pages. The SQL has only names from the catalog, values are parameters.</summary>
internal sealed class ListEndpoint(ContractObject view, SqlContractOptions options)
{
    private readonly List<ListFilter> _filters = [.. ListFilter.Of(view)];

    public Task<Call> Prepare(HttpContext context)
    {
        var query = new QueryValues(context.Request.Query, ListFilter.Reserved.Concat(_filters.Select(filter => filter.Key)));
        var size = query.Number("pageSize", options.DefaultPageSize, options.MaxPageSize);
        var page = query.Number("page", 1, int.MaxValue / options.MaxPageSize);

        var command = new SqlCommand();
        var conditions = new List<string>();
        foreach (var filter in _filters)
        {
            if (query[filter.Key] is { } text)
            {
                var name = $"f{conditions.Count}";
                conditions.Add($"{Naming.Quote(filter.Column.Name)} {filter.Operator} @{name}");
                command.Parameters.Add(
                    SqlTypes.Parameter(name, filter.Column.Type, InputValues.FromText(text, filter.Column.Type, filter.Key))
                );
            }
        }
        command.Parameters.Add(new("@skip", SqlDbType.Int) { Value = (page - 1) * size });
        command.Parameters.Add(new("@take", SqlDbType.Int) { Value = size + 1 });
        command.CommandText = $"""
            select {Json.Columns(view)} from {view.SqlName}
            {(conditions.Count > 0 ? "where " + string.Join(" and ", conditions) : "")}
            order by {Order(query["sort"], query.Flag("desc"))} offset @skip rows fetch next @take rows only
            """;
        return Task.FromResult(new Call(command, (sql, cancellationToken) => Json.RowsAsync(sql, view, size, cancellationToken)));
    }

    /// <summary>Always ends with the id, so that a row is never on two pages.</summary>
    private string Order(string? sort, bool descending)
    {
        var sortable = view.Columns.Where(column => SqlTypes.CanBeSorted(column.Type)).ToList();
        var chosen = sort is null
            ? view.Id ?? sortable.FirstOrDefault()
            : sortable.Find(column => column.JsonName.Equals(sort, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidRequestException(
                    "sort",
                    "Choose one of: " + string.Join(", ", sortable.Select(column => column.JsonName))
                );
        if (chosen is null)
        {
            return "(select null)";
        }
        var order = Naming.Quote(chosen.Name) + (descending ? " desc" : "");
        return view.Id is { } id && id != chosen ? $"{order}, {Naming.Quote(id.Name)}" : order;
    }
}
