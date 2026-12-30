namespace App.SqlContract.Values;

/// <summary>Refused before the database is asked. The field is the name in the API.</summary>
internal sealed class InvalidRequestException(IReadOnlyDictionary<string, string[]> errors) : Exception("The request is wrong.")
{
    public InvalidRequestException(string field, string text)
        : this(new Dictionary<string, string[]> { [field] = [text] }) { }

    public IReadOnlyDictionary<string, string[]> Errors { get; } = errors;
}
