using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

[assembly: AssemblyFixture(typeof(Shop.Api.Tests.ShopApi))]

namespace Shop.Api.Tests;

/// <summary>
/// The service with a database that already has the changelog and the people of tests/1-people.sql. Needs ConnectionStrings__Shop of the
/// account of the service, and ConnectionStrings__Admin only for what a migration would do.
/// </summary>
public sealed class ShopApi : WebApplicationFactory<Program>
{
    public static readonly Guid Anna = new("00000000-0000-0000-0000-00000000000a");
    public static readonly Guid Piotr = new("00000000-0000-0000-0000-00000000000b");
    public static readonly Guid Jan = new("00000000-0000-0000-0000-00000000000d");

    private readonly byte[] _key = RandomNumberGenerator.GetBytes(32);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Logging:LogLevel:Default", "Warning");
        const string bearer = "Authentication:Schemes:Bearer:";
        builder.UseSetting(bearer + "ValidIssuer", "tests");
        builder.UseSetting(bearer + "ValidAudience", "shop");
        builder.UseSetting(bearer + "SigningKeys:0:Issuer", "tests");
        builder.UseSetting(bearer + "SigningKeys:0:Value", Convert.ToBase64String(_key));
    }

    public HttpClient As(Guid person) => As(person.ToString());

    public HttpClient As(string person)
    {
        var token = new JsonWebTokenHandler().CreateToken(
            new SecurityTokenDescriptor
            {
                Issuer = "tests",
                Audience = "shop",
                Subject = new ClaimsIdentity([new Claim("sub", person)]),
                SigningCredentials = new(new SymmetricSecurityKey(_key), SecurityAlgorithms.HmacSha256),
            }
        );
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    public static async Task MigrateAsync(string sql)
    {
        await using var connection = new SqlConnection(Environment.GetEnvironmentVariable("ConnectionStrings__Admin"));
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}

internal static class Requests
{
    /// <summary>The status and the body, which is empty JSON when there is none.</summary>
    public static async Task<(int Status, JsonElement Body)> CallAsync(this HttpClient client, string address, object? body = null)
    {
        using var response = body is null ? await client.GetAsync(address) : await client.PostAsJsonAsync(address, body);
        var text = await response.Content.ReadAsStringAsync();
        return ((int)response.StatusCode, JsonSerializer.Deserialize<JsonElement>(text.Length == 0 ? "{}" : text));
    }

    public static string? Text(this JsonElement json, params string[] path) =>
        path.Aggregate(json, (place, name) => place.GetProperty(name)) is { ValueKind: JsonValueKind.Array } list
            ? list[0].GetString()
            : path.Aggregate(json, (place, name) => place.GetProperty(name)).ToString();
}
