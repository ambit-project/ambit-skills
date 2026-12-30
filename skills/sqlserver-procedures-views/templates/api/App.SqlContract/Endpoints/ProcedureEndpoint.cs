using System.Data;
using System.Text.Json;
using App.SqlContract.Catalog;
using App.SqlContract.Values;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.Data.SqlClient.Server;

namespace App.SqlContract.Endpoints;

/// <summary>A procedure. A field that is missing is not sent, so the default of the parameter works.</summary>
internal sealed class ProcedureEndpoint(ContractObject procedure)
{
    private readonly List<ContractParameter> _outputs = [.. procedure.Parameters.Where(parameter => parameter.IsOutput)];

    public async Task<Call> PrepareAsync(HttpContext context)
    {
        var fields = await FieldsAsync(context.Request);
        var command = new SqlCommand();
        var arguments = new List<string>();
        foreach (var parameter in procedure.Parameters)
        {
            var given = fields.TryGetValue(parameter.JsonName, out var json);
            if (!given && !parameter.IsOutput)
            {
                continue;
            }
            command.Parameters.Add(Parameter(parameter, given ? json : null));
            arguments.Add($"@{parameter.Name} = @{parameter.Name}{(parameter.IsOutput ? " output" : "")}");
        }
        command.CommandText = $"exec {procedure.SqlName} {string.Join(", ", arguments)}";
        return new(command, RunAsync);
    }

    private async Task<Dictionary<string, JsonElement>> FieldsAsync(HttpRequest request)
    {
        // A form of a foreign page cannot send this type, so it cannot use the cookie of a signed-in person.
        if (!request.HasJsonContentType())
        {
            throw new InvalidRequestException("$", "Send JSON, with the content type application/json.");
        }

        var fields = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var body = await JsonDocument.ParseAsync(request.Body, cancellationToken: request.HttpContext.RequestAborted);
            if (body.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidRequestException("$", "Expected an object.");
            }
            foreach (var field in body.RootElement.EnumerateObject())
            {
                if (!fields.TryAdd(field.Name, field.Value.Clone()))
                {
                    throw new InvalidRequestException(field.Name, "Given more than once.");
                }
            }
        }
        catch (JsonException)
        {
            throw new InvalidRequestException("$", "This is not JSON.");
        }

        var inputs = procedure.Parameters.Where(parameter => parameter.IsInput).ToList();
        var known = inputs.Select(parameter => parameter.JsonName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var errors = fields.Keys.Where(name => !known.Contains(name)).ToDictionary(name => name, _ => new[] { "There is no such field." });
        foreach (var parameter in inputs.Where(parameter => parameter.IsRequired))
        {
            if (!fields.TryGetValue(parameter.JsonName, out var value) || value.ValueKind == JsonValueKind.Null)
            {
                errors[parameter.JsonName] = ["Required."];
            }
        }
        return errors.Count == 0 ? fields : throw new InvalidRequestException(errors);
    }

    private static SqlParameter Parameter(ContractParameter parameter, JsonElement? json)
    {
        if (parameter.Table is { } table)
        {
            return new("@" + parameter.Name, SqlDbType.Structured)
            {
                TypeName = table.SqlName,
                Value = Rows(table, json!.Value, parameter.JsonName),
            };
        }
        var value = json is { } given ? InputValues.FromJson(given, parameter.Type, parameter.JsonName) : null;
        var direction =
            !parameter.IsOutput ? ParameterDirection.Input
            : parameter.IsInput ? ParameterDirection.InputOutput
            : ParameterDirection.Output;
        return SqlTypes.Parameter(parameter.Name, parameter.Type, value, direction);
    }

    /// <summary>[{ "productId": …, "quantity": … }], or only values when the type has one column. SqlClient wants null for no rows.</summary>
    private static List<SqlDataRecord>? Rows(TableType table, JsonElement json, string field)
    {
        if (json.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidRequestException(field, "Expected a list.");
        }
        var columns = table.Columns.Select(SqlTypes.Column).ToArray();
        var rows = new List<SqlDataRecord>();
        foreach (var item in json.EnumerateArray())
        {
            var place = $"{field}[{rows.Count}]";
            var row = new SqlDataRecord(columns);
            if (table.Columns is [var only])
            {
                row.SetValue(0, InputValues.FromJson(item, only.Type, place) ?? DBNull.Value);
            }
            else if (item.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidRequestException(place, "Expected an object.");
            }
            else
            {
                foreach (var name in item.EnumerateObject().Select(cell => cell.Name))
                {
                    if (table.Columns.All(column => column.JsonName != name))
                    {
                        throw new InvalidRequestException($"{place}.{name}", "There is no such field.");
                    }
                }
                foreach (var (index, column) in table.Columns.Index())
                {
                    var value = item.TryGetProperty(column.JsonName, out var cell)
                        ? InputValues.FromJson(cell, column.Type, $"{place}.{column.JsonName}")
                        : null;
                    if (value is null && !column.IsNullable)
                    {
                        throw new InvalidRequestException($"{place}.{column.JsonName}", "Required.");
                    }
                    row.SetValue(index, value ?? DBNull.Value);
                }
            }
            rows.Add(row);
        }
        return rows.Count == 0 ? null : rows;
    }

    private async Task<Answer> RunAsync(SqlCommand command, CancellationToken cancellationToken)
    {
        await command.ExecuteNonQueryAsync(cancellationToken);
        if (_outputs.Count == 0)
        {
            return new(204);
        }
        return new(
            200,
            Json.Write(json =>
            {
                json.WriteStartObject();
                foreach (var output in _outputs)
                {
                    json.WritePropertyName(output.JsonName);
                    OutputValues.Write(json, command.Parameters["@" + output.Name].Value, output.Type);
                }
                json.WriteEndObject();
            })
        );
    }
}
