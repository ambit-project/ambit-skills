using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;

namespace App.SqlContract.Endpoints;

/// <summary>Numbers of "throw" as statuses. Only texts of 51xxx are written for people.</summary>
internal static class DatabaseProblems
{
    public static int Status(int number) =>
        number switch
        {
            >= 51300 and <= 51399 => 403,
            >= 51400 and <= 51499 => 404,
            >= 51900 and <= 51999 => 409,
            >= 51000 and <= 51999 => 400,
            // A unique index, then a check or a foreign key.
            2601 or 2627 => 409,
            547 => 400,
            // The victim of a deadlock, and a timeout.
            1205 or -2 => 503,
            _ => 500,
        };

    public static string Title(int status) =>
        status switch
        {
            400 => "Something in the request is wrong.",
            403 => "You are not allowed to do this.",
            404 => "It does not exist.",
            409 => "The current state does not allow this.",
            503 => "The database is busy. Try again.",
            _ => "Something went wrong.",
        };

    public static IResult Of(int status) => Results.Problem(statusCode: status, title: Title(status));

    public static IResult Of(SqlException exception) =>
        Results.Problem(
            statusCode: Status(exception.Number),
            title: Title(Status(exception.Number)),
            detail: exception.Number is >= 51000 and <= 51999 ? exception.Message : null,
            extensions: new Dictionary<string, object?> { ["dbError"] = exception.Number }
        );
}
