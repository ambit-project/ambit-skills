using App.SqlContract.Catalog;
using App.SqlContract.Values;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;

namespace App.SqlContract.Endpoints;

/// <summary>One row of a view by its id.</summary>
internal sealed class RowEndpoint(ContractObject view)
{
    public Task<Call> Prepare(HttpContext context)
    {
        var type = view.Id!.Type;
        var id = InputValues.FromText(context.Request.RouteValues["id"]?.ToString() ?? "", type, "id");
        var command = new SqlCommand($"select {Json.Columns(view)} from {view.SqlName} where [id] = @id");
        command.Parameters.Add(SqlTypes.Parameter("id", type, id));
        return Task.FromResult(new Call(command, ReadAsync));
    }

    private async Task<Answer> ReadAsync(SqlCommand command, CancellationToken cancellationToken)
    {
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? new(200, Json.Row(reader, view)) : new(404);
    }
}
