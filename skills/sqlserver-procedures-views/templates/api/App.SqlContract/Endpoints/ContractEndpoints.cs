using App.SqlContract.Catalog;
using App.SqlContract.Loading;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.Primitives;

namespace App.SqlContract.Endpoints;

/// <summary>One address for each object. ASP.NET Core asks for them again when the catalog has been read again.</summary>
internal sealed class ContractEndpoints(ContractRegistry registry) : EndpointDataSource
{
    private (IReadOnlyList<ContractObject> Objects, IReadOnlyList<Endpoint> Endpoints)? _made;

    public override IReadOnlyList<Endpoint> Endpoints
    {
        get
        {
            var objects = registry.Current;
            if (_made is { } made && ReferenceEquals(made.Objects, objects))
            {
                return made.Endpoints;
            }
            Endpoint[] endpoints = [.. objects.SelectMany(Of)];
            _made = (objects, endpoints);
            return endpoints;
        }
    }

    public override IChangeToken GetChangeToken() => registry.Replaced;

    private IEnumerable<Endpoint> Of(ContractObject source)
    {
        var options = registry.Options;
        switch (source.Kind)
        {
            case ContractKind.View:
                yield return Make("GET", source.Address, source.Operation + "List", new ListEndpoint(source, options).Prepare);
                if (source.Id is not null)
                {
                    yield return Make("GET", source.Address + "/{id}", source.Operation + "Get", new RowEndpoint(source).Prepare);
                }
                break;
            case ContractKind.Function:
                yield return Make("GET", source.Address, source.Operation, new FunctionEndpoint(source, options).Prepare);
                break;
            default:
                yield return Make("POST", source.Address, source.Operation, new ProcedureEndpoint(source).PrepareAsync);
                break;
        }

        Endpoint Make(string method, string address, string name, Func<HttpContext, Task<Call>> prepare)
        {
            var endpoint = new RouteEndpointBuilder(ContractRunner.Handler(options, prepare), RoutePatternFactory.Parse(address), 0)
            {
                DisplayName = $"{method} {address}",
            };
            endpoint.Metadata.Add(new HttpMethodMetadata([method]));
            endpoint.Metadata.Add(new EndpointNameMetadata(name));
            endpoint.Metadata.Add(new AuthorizeAttribute { Policy = options.Policy });
            return endpoint.Build();
        }
    }
}
