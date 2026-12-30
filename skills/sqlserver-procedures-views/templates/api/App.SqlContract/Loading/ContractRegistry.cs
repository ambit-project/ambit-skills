using App.SqlContract.Catalog;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;

namespace App.SqlContract.Loading;

/// <summary>What the API is made from now. It is replaced as a whole, so nobody sees a half of the new one.</summary>
internal sealed partial class ContractRegistry(IOptions<SqlContractOptions> options, ILogger<ContractRegistry> logger) : IDisposable
{
    private readonly SemaphoreSlim _oneAtATime = new(1, 1);
    private volatile IReadOnlyList<ContractObject> _current = [];
    private CancellationTokenSource _replaced = new();

    public SqlContractOptions Options => options.Value;

    public IReadOnlyList<ContractObject> Current => _current;

    /// <summary>Take it before <see cref="Current"/>, so that a change in between is not missed.</summary>
    public IChangeToken Replaced => new CancellationChangeToken(Volatile.Read(ref _replaced).Token);

    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        await _oneAtATime.WaitAsync(cancellationToken);
        try
        {
            var problems = new List<string>();
            var objects = new List<ContractObject>();
            await using (var connection = new SqlConnection(Options.ConnectionString))
            {
                await connection.OpenAsync(cancellationToken);
                foreach (var module in Options.Modules)
                {
                    var schema = module + "_app";
                    var catalog = await CatalogReader.ReadAsync(connection, schema, cancellationToken);
                    objects.AddRange(ContractBuilder.Build(module, schema, catalog, problems));
                }
            }
            if (problems.Count > 0)
            {
                throw new InvalidContractException(string.Join(Environment.NewLine, problems));
            }

            _current = objects;
            LogLoaded(objects.Count);
            // The old one is not disposed, because somebody may still be reading its token.
            await Interlocked.Exchange(ref _replaced, new()).CancelAsync();
        }
        finally
        {
            _oneAtATime.Release();
        }
    }

    public void Dispose()
    {
        _oneAtATime.Dispose();
        _replaced.Dispose();
    }

    [LoggerMessage(LogLevel.Information, "The API has {Count} objects of the database")]
    private partial void LogLoaded(int count);
}

internal sealed class LoadAtStart(ContractRegistry registry) : IHostedLifecycleService
{
    /// <summary>Before the server listens.</summary>
    public Task StartingAsync(CancellationToken cancellationToken) => registry.LoadAsync(cancellationToken);

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StartedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
