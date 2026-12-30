using System.Data;
using App.SqlContract.Values;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace App.SqlContract.Endpoints;

/// <param name="Read">Runs the command. Gives the whole answer, or nothing when there is nothing to say.</param>
internal sealed record Call(SqlCommand Command, Func<SqlCommand, CancellationToken, Task<Answer>> Read);

internal sealed record Answer(int Status, byte[]? Json = null);

internal static partial class ContractRunner
{
    /// <summary>
    /// The request is read before a connection is taken, and the answer is written after it is given back. So a slow client does not hold it.
    /// </summary>
    public static RequestDelegate Handler(SqlContractOptions options, Func<HttpContext, Task<Call>> prepare) =>
        async context =>
        {
            var cancellationToken = context.RequestAborted;
            try
            {
                if (options.Person(context) is not { } person)
                {
                    await DatabaseProblems.Of(StatusCodes.Status403Forbidden).ExecuteAsync(context);
                    return;
                }
                var call = await prepare(context);
                await using var command = call.Command;
                var answer = await RunAsync(options, person, call, cancellationToken);

                if (answer.Status == StatusCodes.Status404NotFound)
                {
                    await DatabaseProblems.Of(answer.Status).ExecuteAsync(context);
                    return;
                }
                context.Response.StatusCode = answer.Status;
                if (answer.Json is { } json)
                {
                    context.Response.ContentType = "application/json; charset=utf-8";
                    await context.Response.Body.WriteAsync(json, cancellationToken);
                }
            }
            catch (Exception) when (cancellationToken.IsCancellationRequested)
            {
                // The client has gone, so there is nobody to answer.
            }
            catch (InvalidRequestException exception)
            {
                await Results.ValidationProblem(exception.Errors).ExecuteAsync(context);
            }
            catch (SqlException exception)
            {
                if (DatabaseProblems.Status(exception.Number) >= 500)
                {
                    LogFailed(Logger(context), exception, exception.Number, context.Request.Path);
                }
                await DatabaseProblems.Of(exception).ExecuteAsync(context);
            }
        };

    private static async Task<Answer> RunAsync(SqlContractOptions options, Guid person, Call call, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(options.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using (
            var actor = new SqlCommand("exec sys.sp_set_session_context @key = N'actor_id', @value = @person, @read_only = 1", connection)
        )
        {
            // Nothing can change it later. The pool clears it before the next request.
            actor.Parameters.Add(new("@person", SqlDbType.UniqueIdentifier) { Value = person });
            await actor.ExecuteNonQueryAsync(cancellationToken);
        }
        call.Command.Connection = connection;
        call.Command.CommandTimeout = options.CommandTimeoutSeconds;
        return await call.Read(call.Command, cancellationToken);
    }

    private static ILogger Logger(HttpContext context) =>
        context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("App.SqlContract");

    [LoggerMessage(LogLevel.Error, "The database refused with {Number} at {Path}")]
    private static partial void LogFailed(ILogger logger, Exception exception, int number, PathString path);
}
