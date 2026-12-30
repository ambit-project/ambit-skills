namespace App.SqlContract;

/// <summary>Something in the schema cannot become an API. The message has all the problems.</summary>
public sealed class InvalidContractException(string message) : Exception(message);
