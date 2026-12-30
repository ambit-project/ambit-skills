namespace Shop.Api.Tests;

public sealed class ContractTests(ShopApi api)
{
    private const string Reload = "/internal/sql-contract/reload";

    private readonly HttpClient _anna = api.As(ShopApi.Anna);

    /// <summary>A new view or procedure becomes public, so it has to be added here on purpose.</summary>
    [Fact]
    public async Task TheApiHasOnlyWhatIsMeantToBePublic()
    {
        var (_, document) = await _anna.CallAsync("/openapi/shop.json");
        var operations = document
            .GetProperty("paths")
            .EnumerateObject()
            .Where(path => !path.Name.Contains("test-", StringComparison.Ordinal))
            .SelectMany(path =>
                path.Value.EnumerateObject().Select(method => $"{method.Name} {path.Name} {method.Value.Text("operationId")}")
            );
        Assert.Equal(
            [
                "post /api/shop/order-create shopOrderCreate",
                "post /api/shop/order-ship shopOrderShip",
                "get /api/shop/orders shopOrdersList",
                "get /api/shop/orders/{id} shopOrdersGet",
                "get /api/shop/orders-by-month shopOrdersByMonth",
            ],
            operations
        );
    }

    /// <summary>One test, because the schema is shared.</summary>
    [Fact]
    public async Task AfterAReloadTheNewObjectsWorkAndWrongOnesChangeNothing()
    {
        try
        {
            await ShopApi.MigrateAsync(
                "create type shop_app.test_lines as table (product nvarchar(50) not null, quantity int not null, note nvarchar(50))"
            );
            await ShopApi.MigrateAsync(
                """
                create procedure shop_app.test_lines_add -- @lines = null, this is only a comment
                    @lines shop_app.test_lines readonly, @text nvarchar(20) = N'a = ''@x'' b', @total int = null output as begin
                    select @total = coalesce(sum(quantity), 0) + len(@text) from @lines end
                """
            );
            Assert.Equal(404, (await _anna.CallAsync("/api/shop/test-lines-add", new { })).Status);
            Assert.Equal(200, (await _anna.CallAsync(Reload, new { })).Status);

            var lines = new object[]
            {
                new { product = "Oak", quantity = 2 },
                new
                {
                    product = "Ash",
                    quantity = 3,
                    note = "x",
                },
            };
            Assert.Equal("15", (await _anna.CallAsync("/api/shop/test-lines-add", new { lines })).Body.Text("total"));
            Assert.Equal(
                "2",
                (await _anna.CallAsync("/api/shop/test-lines-add", new { lines = Array.Empty<object>(), text = "ab" })).Body.Text("total")
            );
            var (status, body) = await _anna.CallAsync("/api/shop/test-lines-add", new { lines = new[] { new { product = "Oak" } } });
            Assert.Equal((400, "Required."), (status, body.Text("errors", "lines[0].quantity")));

            await ShopApi.MigrateAsync(
                "create view shop_app.test_wrong as select cast(1 as float) as number, 1 as page, 2 as a_b, 3 as ab_"
            );
            await ShopApi.MigrateAsync("create function shop_app.test_scalar() returns int as begin return 1 end");
            (status, body) = await _anna.CallAsync(Reload, new { });
            Assert.Equal(409, status);
            Assert.Contains("test_wrong: number has the type float", body.Text("detail"));
            Assert.Contains("test_wrong: two filters would have the name page", body.Text("detail"));
            Assert.Contains("test_scalar: a function has to be inline", body.Text("detail"));
            Assert.Equal(200, (await _anna.CallAsync("/api/shop/orders")).Status);
        }
        finally
        {
            await ShopApi.MigrateAsync(
                """
                drop function if exists shop_app.test_scalar;
                drop view if exists shop_app.test_wrong;
                drop procedure if exists shop_app.test_lines_add;
                drop type if exists shop_app.test_lines;
                """
            );
        }
        Assert.Equal(200, (await _anna.CallAsync(Reload, new { })).Status);
        Assert.Equal(404, (await _anna.CallAsync("/api/shop/test-lines-add", new { })).Status);
    }
}
