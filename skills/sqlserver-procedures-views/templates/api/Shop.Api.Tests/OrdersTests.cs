using System.Text;

namespace Shop.Api.Tests;

public sealed class OrdersTests(ShopApi api)
{
    private const string Create = "/api/shop/order-create";
    private const string Ship = "/api/shop/order-ship";
    private const string Orders = "/api/shop/orders";

    private readonly HttpClient _anna = api.As(ShopApi.Anna);

    private async Task<string> AddAsync(string customer, decimal netPrice = 10)
    {
        var (status, body) = await _anna.CallAsync(Create, new { customerName = customer, netPrice });
        Assert.Equal(200, status);
        return body.Text("id")!;
    }

    [Fact]
    public async Task AnOrderIsAddedWithTheDefaultOfTheProcedureAndShipped()
    {
        var id = await AddAsync(" Oak ", 10.5m);

        var (_, order) = await _anna.CallAsync($"{Orders}/{id}");
        Assert.Equal(
            ["Oak", "10.5000", "PLN", "new"],
            new[] { "customerName", "netPrice", "currencyCode", "status" }.Select(name => order.Text(name))
        );
        Assert.EndsWith("Z", order.Text("createdAt"));

        var rowVersion = order.Text("rowVersion");
        var (shipped, answer) = await _anna.CallAsync(Ship, new { id, rowVersion });
        Assert.Equal(200, shipped);
        Assert.NotEqual(rowVersion, answer.Text("rowVersion"));

        var (again, refusal) = await _anna.CallAsync(Ship, new { id, rowVersion });
        Assert.Equal((409, "51901"), (again, refusal.Text("dbError")));
    }

    [Fact]
    public async Task ARefusalOfTheDatabaseHasItsTextAndNumber()
    {
        var (status, body) = await _anna.CallAsync(Create, new { customerName = "Oak", netPrice = 0 });
        Assert.Equal((400, "51002"), (status, body.Text("dbError")));
        Assert.StartsWith("Enter a price", body.Text("detail"));

        (status, _) = await api.As(ShopApi.Jan).CallAsync(Create, new { customerName = "Oak", netPrice = 1 });
        Assert.Equal(403, status);
    }

    [Theory]
    [InlineData("""{ "customerName": "Oak" }""", "netPrice", "Required.")]
    [InlineData("""{ "customerName": "Oak", "netPrice": null }""", "netPrice", "Required.")]
    [InlineData("""{ "customerName": "Oak", "netPrice": "many" }""", "netPrice", "Expected a number.")]
    [InlineData("""{ "customerName": "Oak", "netPrice": 1.00001 }""", "netPrice", "At most 4 decimal places.")]
    [InlineData("""{ "customerName": "Oak", "netPrice": 1e15 }""", "netPrice", "At most 15 digits before the decimal point.")]
    [InlineData("""{ "customerName": "Oak", "netPrice": 1, "currencyCode": "01234567890" }""", "currencyCode", "At most 10 characters.")]
    [InlineData("""{ "customerName": "Oak", "netPrice": 1, "ownerId": "x" }""", "ownerId", "There is no such field.")]
    [InlineData("""{ "customerName": "Oak", "netPrice": 1, "id": "x" }""", "id", "There is no such field.")]
    [InlineData("""{ "netPrice": 1, "NetPrice": 2 }""", "NetPrice", "Given more than once.")]
    [InlineData("{", "$", "This is not JSON.")]
    [InlineData("[]", "$", "Expected an object.")]
    public async Task AWrongFieldIsNamed(string body, string field, string text)
    {
        using var content = new StringContent(body, Encoding.UTF8, "application/json");
        using var response = await _anna.PostAsync(Create, content, TestContext.Current.CancellationToken);
        Assert.Equal(400, (int)response.StatusCode);
        var problem = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(text, problem.RootElement.Text("errors", field));
    }

    [Fact]
    public async Task AFormOfAForeignPageIsRefused()
    {
        using var content = new StringContent("""{ "customerName": "Oak", "netPrice": 1 }""", Encoding.UTF8, "text/plain");
        using var response = await _anna.PostAsync(Create, content, TestContext.Current.CancellationToken);
        Assert.Equal(400, (int)response.StatusCode);
    }

    [Fact]
    public async Task SomebodyElsesOrderDoesNotExist()
    {
        var id = await AddAsync("Hidden");
        var piotr = api.As(ShopApi.Piotr);

        // One after another on the same connections: nothing of Anna may stay in them.
        for (var time = 0; time < 5; time++)
        {
            Assert.Equal(200, (await _anna.CallAsync($"{Orders}/{id}")).Status);
            var (hidden, problem) = await piotr.CallAsync($"{Orders}/{id}");
            Assert.Equal((404, "It does not exist."), (hidden, problem.Text("title")));
        }
        var (status, body) = await piotr.CallAsync(Ship, new { id, rowVersion = "AAAAAAAAAAA=" });
        Assert.Equal((404, "51401"), (status, body.Text("dbError")));
    }

    [Fact]
    public async Task AListHasFiltersSortingAndPages()
    {
        var name = $"List {Guid.NewGuid():N}";
        foreach (var price in new[] { 3, 1, 2 })
        {
            await AddAsync(name[..^1] + price, price);
        }

        var (_, first) = await _anna.CallAsync($"{Orders}?status=new&netPriceFrom=1&netPriceTo=4&sort=netPrice&desc=true&pageSize=2");
        Assert.Equal(2, first.GetProperty("items").GetArrayLength());
        Assert.True(first.GetProperty("hasMore").GetBoolean());
        Assert.Equal("3.0000", first.GetProperty("items")[0].Text("netPrice"));

        var (_, future) = await _anna.CallAsync($"{Orders}?createdAtFrom=2999-01-01");
        Assert.Equal(0, future.GetProperty("items").GetArrayLength());
    }

    [Theory]
    [InlineData("customer=x", "customer")]
    [InlineData("status=new&status=shipped", "status")]
    [InlineData("ownerId=x", "ownerId")]
    [InlineData("sort=rowVersion", "sort")]
    [InlineData("pageSize=1000", "pageSize")]
    [InlineData("page=99999999", "page")]
    [InlineData("desc=maybe", "desc")]
    public async Task AWrongFilterIsRefused(string query, string field)
    {
        var (status, body) = await _anna.CallAsync($"{Orders}?{query}");
        Assert.Equal(400, status);
        Assert.NotEmpty(body.Text("errors", field)!);
    }

    [Fact]
    public async Task AReportHasRequiredParameters()
    {
        var (status, body) = await _anna.CallAsync($"/api/shop/orders-by-month?year={DateTime.UtcNow.Year}&currencyCode=PLN");
        Assert.Equal((200, 12), (status, body.GetProperty("items").GetArrayLength()));
        Assert.EndsWith("-01-01", body.GetProperty("items")[0].Text("month"));

        (status, body) = await _anna.CallAsync("/api/shop/orders-by-month?year=2027");
        Assert.Equal((400, "Required."), (status, body.Text("errors", "currencyCode")));
    }

    [Fact]
    public async Task WithoutAPersonThereIsNothing()
    {
        Assert.Equal(401, (await api.CreateClient().CallAsync(Orders)).Status);
        Assert.Equal(403, (await api.As("a program").CallAsync(Orders)).Status);
    }
}
