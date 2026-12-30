using App.SqlContract.Values;
using Microsoft.AspNetCore.Http;

namespace App.SqlContract.Endpoints;

/// <summary>The query of the address. An unknown name is refused, because a mistyped filter would quietly show everything.</summary>
internal sealed class QueryValues
{
    private readonly IQueryCollection _query;

    public QueryValues(IQueryCollection query, IEnumerable<string> known)
    {
        _query = query;
        var names = known.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var wrong = query
            .Where(item => !names.Contains(item.Key) || item.Value.Count > 1)
            .ToDictionary(
                item => item.Key,
                item => new[] { names.Contains(item.Key) ? "Given more than once." : "There is no such parameter." }
            );
        if (wrong.Count > 0)
        {
            throw new InvalidRequestException(wrong);
        }
    }

    public string? this[string name] => _query.TryGetValue(name, out var value) ? value.ToString() : null;

    public int Number(string name, int missing, int max) =>
        this[name] is not { } text ? missing
        : int.TryParse(text, out var number) && number >= 1 && number <= max ? number
        : throw new InvalidRequestException(name, $"Expected a number from 1 to {max}.");

    public bool Flag(string name) =>
        this[name] is { } text
        && (bool.TryParse(text, out var flag) ? flag : throw new InvalidRequestException(name, "Expected true or false."));
}
