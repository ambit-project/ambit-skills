using App.SqlContract.Values;

namespace App.SqlContract.Catalog;

/// <summary>Turns the catalog into the API, or says everything that is wrong with it.</summary>
internal static class ContractBuilder
{
    public static IReadOnlyList<ContractObject> Build(string module, string schema, RawCatalog catalog, List<string> problems)
    {
        if (!catalog.SchemaExists)
        {
            problems.Add($"{schema}: there is no such schema, or this service has no right to it");
        }
        return [.. catalog.Objects.Select(raw => Make(raw, text => problems.Add($"{schema}.{raw.Name}: {text}"))).OfType<ContractObject>()];

        ContractObject? Make(RawObject raw, Action<string> problem)
        {
            if (raw.Type is "FN" or "TF")
            {
                problem("a function has to be inline, with returns table as return. A helper goes to the schema with the tables");
                return null;
            }
            if (!raw.GoodSettings)
            {
                problem("it was made with ansi_nulls or quoted_identifier off. Make it again with both on");
            }

            var kind = raw.Type switch
            {
                "V" => ContractKind.View,
                "P" => ContractKind.Procedure,
                _ => ContractKind.Function,
            };
            var columns = catalog.Columns[raw.Id].ToList();
            var parameters = Parameters(raw, kind, problem);
            var result = new ContractObject(module, schema, raw.Name, kind, columns, parameters);

            foreach (var column in columns.Where(column => !SqlTypes.IsKnown(column.Type)))
            {
                problem($"{column.Name} has the type {column.Type.Name}, which is not supported");
            }
            foreach (var name in Repeated(columns.Select(column => column.JsonName)))
            {
                problem($"two columns would have the name {name}");
            }
            if (kind == ContractKind.View)
            {
                foreach (var name in Repeated(ListFilter.Reserved.Concat(ListFilter.Of(result).Select(filter => filter.Key))))
                {
                    problem($"two filters would have the name {name}");
                }
            }
            return result;
        }

        List<ContractParameter> Parameters(RawObject raw, ContractKind kind, Action<string> problem)
        {
            IReadOnlySet<string> defaults = new HashSet<string>();
            if (kind == ContractKind.Procedure && catalog.Parameters[raw.Id].Any())
            {
                if (raw.Definition is null)
                {
                    problem($"its text is not visible, so defaults are not known. Run: grant view definition on schema::{schema}");
                }
                else if (ParameterDefaults.In(raw.Definition) is { } found)
                {
                    defaults = found;
                }
                else
                {
                    problem("its text could not be read, so defaults are not known");
                }
            }

            var parameters = new List<ContractParameter>();
            foreach (var parameter in catalog.Parameters[raw.Id])
            {
                var table = parameter.TableType is { } name ? new TableType(name, [.. catalog.TableTypes[name]]) : null;
                parameters.Add(new(parameter.Name, parameter.Type, parameter.IsOutput, defaults.Contains(parameter.Name), table));
                var types = table is null
                    ? [(parameter.Name, parameter.Type)]
                    : table.Columns.Select(column => ($"{parameter.Name}.{column.Name}", column.Type));
                foreach (var (place, type) in types.Where(item => !SqlTypes.IsKnown(item.Item2)))
                {
                    problem($"@{place} has the type {type.Name}, which is not supported");
                }
            }
            foreach (var name in Repeated(parameters.Select(parameter => parameter.JsonName)))
            {
                problem($"two parameters would have the name {name}");
            }
            return parameters;
        }
    }

    private static IEnumerable<string> Repeated(IEnumerable<string> names) =>
        names.GroupBy(name => name, StringComparer.OrdinalIgnoreCase).Where(group => group.Count() > 1).Select(group => group.Key);
}
