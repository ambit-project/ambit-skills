using Microsoft.AspNetCore.Http;

namespace App.SqlContract;

public sealed class SqlContractOptions
{
    public string ConnectionString { get; set; } = "";

    /// <summary>"shop" makes /api/shop from the schema shop_app. Everything in that schema is public.</summary>
    public IList<string> Modules { get; } = [];

    /// <summary>Who is asking. It goes to session_context(N'actor_id'). Without a person the answer is 403.</summary>
    public Func<HttpContext, Guid?> Person { get; set; } = _ => null;

    /// <summary>A policy of authorization. Without it a signed-in person is enough.</summary>
    public string? Policy { get; set; }

    public int DefaultPageSize { get; set; } = 50;

    public int MaxPageSize { get; set; } = 200;

    /// <summary>A function gives at most this many rows, and then says "hasMore".</summary>
    public int MaxFunctionRows { get; set; } = 5000;

    public int CommandTimeoutSeconds { get; set; } = 30;
}
