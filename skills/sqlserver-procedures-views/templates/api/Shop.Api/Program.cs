using System.Security.Claims;
using App.SqlContract;

var builder = WebApplication.CreateBuilder(args);

// Settings of tokens are in Authentication:Schemes:Bearer. "dotnet user-jwts create" writes them for development.
builder.Services.AddAuthentication().AddJwtBearer();
builder.Services.AddAuthorization();
builder.Services.AddProblemDetails();
builder.Services.AddSqlContract(options =>
{
    options.ConnectionString = builder.Configuration.GetConnectionString("Shop")
        ?? throw new InvalidOperationException("Set ConnectionStrings:Shop.");
    options.Modules.Add("shop");
    options.Person = context => Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
});

var app = builder.Build();
app.UseExceptionHandler();
app.MapSqlContract();

// Give both a policy of your own when the service can be reached by strangers.
app.MapSqlContractReload("/internal/sql-contract/reload").RequireAuthorization();
app.MapSqlContractDescription("/openapi/shop.json").AllowAnonymous();
await app.RunAsync();
