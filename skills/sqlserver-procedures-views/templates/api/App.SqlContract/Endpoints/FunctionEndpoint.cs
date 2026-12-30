using System.Data;
using App.SqlContract.Catalog;
using App.SqlContract.Values;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;

namespace App.SqlContract.Endpoints;

/// <summary>An inline function. All its parameters are required.</summary>
internal sealed class FunctionEndpoint(ContractObject function, SqlContractOptions options)
{
    public Task<Call> Prepare(HttpContext context)
    {
        var query = new QueryValues(context.Request.Query, function.Parameters.Select(parameter => parameter.JsonName));
        var missing = function.Parameters.Where(parameter => query[parameter.JsonName] is null).ToList();
        if (missing.Count > 0)
        {
            throw new InvalidRequestException(missing.ToDictionary(parameter => parameter.JsonName, _ => new[] { "Required." }));
        }

        var command = new SqlCommand();
        foreach (var parameter in function.Parameters)
        {
            var value = InputValues.FromText(query[parameter.JsonName]!, parameter.Type, parameter.JsonName);
            command.Parameters.Add(SqlTypes.Parameter(parameter.Name, parameter.Type, value));
        }
        var arguments = string.Join(", ", function.Parameters.Select(parameter => "@" + parameter.Name));
        command.Parameters.Add(new("@take__", SqlDbType.Int) { Value = options.MaxFunctionRows + 1 });
        command.CommandText = $"select top (@take__) {Json.Columns(function)} from {function.SqlName}({arguments})";
        return Task.FromResult(new Call(command, (sql, token) => Json.RowsAsync(sql, function, options.MaxFunctionRows, token)));
    }
}
