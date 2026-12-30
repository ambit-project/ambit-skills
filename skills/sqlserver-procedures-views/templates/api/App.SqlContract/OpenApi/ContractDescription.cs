using System.Text.Json.Nodes;
using App.SqlContract.Catalog;
using App.SqlContract.Endpoints;
using App.SqlContract.Values;

namespace App.SqlContract.OpenApi;

/// <summary>The OpenAPI document, from which a client is generated.</summary>
internal static class ContractDescription
{
    public static JsonObject Of(IReadOnlyList<ContractObject> objects, SqlContractOptions options)
    {
        var paths = new JsonObject();
        var schemas = new JsonObject { ["Problem"] = Problem() };
        foreach (var source in objects)
        {
            var type = Naming.Pascal($"{source.Module}_{source.Name}");
            if (source.Kind == ContractKind.Procedure)
            {
                AddProcedure(source, type);
                continue;
            }

            schemas[type + "Row"] = Object(
                source.Columns.Select(column => (column.JsonName, SqlTypes.Schema(column.Type, column.IsNullable), true))
            );
            schemas[type + "Rows"] = Object([
                ("items", new JsonObject { ["type"] = "array", ["items"] = Ref(type + "Row") }, true),
                ("hasMore", new JsonObject { ["type"] = "boolean" }, true),
            ]);
            var isView = source.Kind == ContractKind.View;
            paths[source.Address] = new JsonObject
            {
                ["get"] = Operation(
                    source,
                    source.Operation + (isView ? "List" : ""),
                    isView
                        ? ListParameters(source, options)
                        : source.Parameters.Select(parameter => Query(parameter.JsonName, SqlTypes.Schema(parameter.Type), required: true)),
                    type + "Rows",
                    [400, 403]
                ),
            };
            if (isView && source.Id is { } id)
            {
                var place = new JsonObject
                {
                    ["name"] = "id",
                    ["in"] = "path",
                    ["required"] = true,
                    ["schema"] = SqlTypes.Schema(id.Type),
                };
                paths[source.Address + "/{id}"] = new JsonObject
                {
                    ["get"] = Operation(source, source.Operation + "Get", [place], type + "Row", [400, 403, 404]),
                };
            }
        }
        return new()
        {
            ["openapi"] = "3.1.1",
            ["info"] = new JsonObject { ["title"] = string.Join(", ", options.Modules), ["version"] = "1" },
            ["paths"] = paths,
            ["components"] = new JsonObject { ["schemas"] = schemas },
        };

        void AddProcedure(ContractObject source, string type)
        {
            schemas[type + "Request"] = Object(
                source
                    .Parameters.Where(parameter => parameter.IsInput)
                    .Select(parameter =>
                        (
                            parameter.JsonName,
                            parameter.Table is { } table ? Rows(table) : SqlTypes.Schema(parameter.Type, !parameter.IsRequired),
                            parameter.IsRequired
                        )
                    )
            );
            var outputs = source.Parameters.Where(parameter => parameter.IsOutput).ToList();
            if (outputs.Count > 0)
            {
                schemas[type + "Result"] = Object(
                    outputs.Select(output => (output.JsonName, SqlTypes.Schema(output.Type, nullable: true), true))
                );
            }
            var operation = Operation(source, source.Operation, [], outputs.Count > 0 ? type + "Result" : null, [400, 403, 404, 409]);
            operation["requestBody"] = new JsonObject { ["required"] = true, ["content"] = Content("application/json", type + "Request") };
            paths[source.Address] = new JsonObject { ["post"] = operation };
        }
    }

    private static IEnumerable<JsonObject> ListParameters(ContractObject view, SqlContractOptions options)
    {
        yield return Query(
            "page",
            new()
            {
                ["type"] = "integer",
                ["minimum"] = 1,
                ["default"] = 1,
            }
        );
        yield return Query(
            "pageSize",
            new()
            {
                ["type"] = "integer",
                ["minimum"] = 1,
                ["maximum"] = options.MaxPageSize,
                ["default"] = options.DefaultPageSize,
            }
        );
        var sortable = view.Columns.Where(column => SqlTypes.CanBeSorted(column.Type)).Select(column => (JsonNode)column.JsonName);
        yield return Query("sort", new() { ["type"] = "string", ["enum"] = new JsonArray([.. sortable]) });
        yield return Query("desc", new() { ["type"] = "boolean" });
        foreach (var filter in ListFilter.Of(view))
        {
            yield return Query(filter.Key, SqlTypes.Schema(filter.Column.Type));
        }
    }

    private static JsonObject Operation(
        ContractObject source,
        string name,
        IEnumerable<JsonObject> parameters,
        string? result,
        IEnumerable<int> refusals
    )
    {
        var responses = new JsonObject
        {
            [result is null ? "204" : "200"] = result is null
                ? new JsonObject { ["description"] = "Done." }
                : new JsonObject { ["description"] = "OK", ["content"] = Content("application/json", result) },
            ["401"] = new JsonObject { ["description"] = "Sign in first." },
        };
        foreach (var status in refusals)
        {
            responses[$"{status}"] = new JsonObject
            {
                ["description"] = DatabaseProblems.Title(status),
                ["content"] = Content("application/problem+json", "Problem"),
            };
        }
        return new()
        {
            ["operationId"] = name,
            ["tags"] = new JsonArray(source.Module),
            ["parameters"] = new JsonArray([.. parameters]),
            ["responses"] = responses,
        };
    }

    private static JsonObject Rows(TableType table) =>
        new()
        {
            ["type"] = "array",
            ["items"] = table.Columns is [var only]
                ? SqlTypes.Schema(only.Type)
                : Object(
                    table.Columns.Select(column => (column.JsonName, SqlTypes.Schema(column.Type, column.IsNullable), !column.IsNullable))
                ),
        };

    private static JsonObject Problem()
    {
        var texts = new JsonObject
        {
            ["type"] = "array",
            ["items"] = new JsonObject { ["type"] = "string" },
        };
        return Object([
            ("title", new() { ["type"] = "string" }, false),
            ("status", new() { ["type"] = "integer" }, false),
            ("detail", new() { ["type"] = "string" }, false),
            ("dbError", new() { ["type"] = "integer" }, false),
            ("errors", new() { ["type"] = "object", ["additionalProperties"] = texts }, false),
        ]);
    }

    private static JsonObject Object(IEnumerable<(string Name, JsonObject Schema, bool Required)> fields)
    {
        var properties = new JsonObject();
        var required = new JsonArray();
        foreach (var field in fields)
        {
            properties[field.Name] = field.Schema;
            if (field.Required)
            {
                required.Add(field.Name);
            }
        }
        var schema = new JsonObject { ["type"] = "object", ["properties"] = properties };
        if (required.Count > 0)
        {
            schema["required"] = required;
        }
        return schema;
    }

    private static JsonObject Query(string name, JsonObject schema, bool required = false) =>
        new()
        {
            ["name"] = name,
            ["in"] = "query",
            ["required"] = required,
            ["schema"] = schema,
        };

    private static JsonObject Content(string type, string schema) => new() { [type] = new JsonObject { ["schema"] = Ref(schema) } };

    private static JsonObject Ref(string schema) => new() { ["$ref"] = $"#/components/schemas/{schema}" };
}
