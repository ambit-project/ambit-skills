namespace App.SqlContract.Catalog;

public enum ContractKind
{
    View,
    Function,
    Procedure,
}

/// <param name="Length">In characters or bytes. -1 is "max".</param>
public sealed record SqlType(string Name, int Length, byte Precision, byte Scale);

public sealed record ContractColumn(string Name, SqlType Type, bool IsNullable)
{
    public string JsonName => Naming.Camel(Name);
}

public sealed record TableType(string SqlName, IReadOnlyList<ContractColumn> Columns);

public sealed record ContractParameter(string Name, SqlType Type, bool IsOutput, bool HasDefault, TableType? Table)
{
    public string JsonName => Naming.Camel(Name);

    /// <summary>"@id … = null output" only comes back. "@row_version … output" goes in and comes back.</summary>
    public bool IsInput => !(IsOutput && HasDefault);

    /// <summary>A missing table is an empty one, so it is never required.</summary>
    public bool IsRequired => IsInput && !HasDefault && Table is null;
}

public sealed record ContractObject(
    string Module,
    string Schema,
    string Name,
    ContractKind Kind,
    IReadOnlyList<ContractColumn> Columns,
    IReadOnlyList<ContractParameter> Parameters
)
{
    public string SqlName => $"{Naming.Quote(Schema)}.{Naming.Quote(Name)}";

    public string Address => $"/api/{Module}/{Name.Replace('_', '-')}";

    /// <summary>The name of the function in a generated client.</summary>
    public string Operation => Naming.Camel($"{Module}_{Name}");

    public ContractColumn? Id => Columns.FirstOrDefault(column => column is { Name: "id", Type.Name: "uniqueidentifier" });
}
