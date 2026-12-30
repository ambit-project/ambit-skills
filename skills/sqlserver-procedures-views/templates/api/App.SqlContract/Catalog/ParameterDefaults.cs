using Microsoft.SqlServer.TransactSql.ScriptDom;

namespace App.SqlContract.Catalog;

/// <summary>SQL Server keeps the defaults of parameters only in the text of a procedure.</summary>
internal static class ParameterDefaults
{
    /// <summary>Names of parameters with a default, without "@". Nothing when the text cannot be read.</summary>
    public static IReadOnlySet<string>? In(string definition)
    {
        using var text = new StringReader(definition);
        var tree = new TSql170Parser(initialQuotedIdentifiers: true).Parse(text, out var errors);
        if (errors.Count > 0)
        {
            return null;
        }
        var found = new Finder();
        tree.Accept(found);
        return found.Names;
    }

    private sealed class Finder : TSqlFragmentVisitor
    {
        public HashSet<string> Names { get; } = new(StringComparer.OrdinalIgnoreCase);

        public override void Visit(ProcedureParameter node)
        {
            if (node.Value is not null)
            {
                Names.Add(node.VariableName.Value.TrimStart('@'));
            }
        }
    }
}
