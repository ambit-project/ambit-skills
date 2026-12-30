using App.SqlContract.Endpoints;
using App.SqlContract.Loading;
using App.SqlContract.OpenApi;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace App.SqlContract;

public static class SqlContractSetup
{
    /// <summary>The catalog is read before the first request. When something is wrong with it, the service does not start.</summary>
    public static void AddSqlContract(this IServiceCollection services, Action<SqlContractOptions> configure)
    {
        services.Configure(configure);
        services.AddSingleton<ContractRegistry>();
        services.AddSingleton<ContractEndpoints>();
        services.AddHostedService<LoadAtStart>();
    }

    public static void MapSqlContract(this IEndpointRouteBuilder app) =>
        app.DataSources.Add(app.ServiceProvider.GetRequiredService<ContractEndpoints>());

    /// <summary>To call after migrations. When it fails, the previous API stays.</summary>
    public static IEndpointConventionBuilder MapSqlContractReload(this IEndpointRouteBuilder app, string pattern) =>
        app.MapPost(pattern, async (ContractRegistry registry, CancellationToken cancellationToken) =>
            {
                try
                {
                    await registry.LoadAsync(cancellationToken);
                    return Results.Ok();
                }
                catch (InvalidContractException exception)
                {
                    return Results.Problem(statusCode: StatusCodes.Status409Conflict, detail: exception.Message);
                }
            })
            .ExcludeFromDescription();

    public static IEndpointConventionBuilder MapSqlContractDescription(this IEndpointRouteBuilder app, string pattern) =>
        app.MapGet(pattern, (ContractRegistry registry) =>
                Results.Text(ContractDescription.Of(registry.Current, registry.Options).ToJsonString(), "application/json")
            )
            .ExcludeFromDescription();
}
