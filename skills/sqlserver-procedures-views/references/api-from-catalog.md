# The API from the catalog

[`templates/api`](../templates/api) makes an HTTP API from the schema `shop_app`, in ASP.NET Core. It reads the catalog of SQL Server at the start of the
service, so there are no endpoints, models or queries to write in C#. The library is `App.SqlContract`, and it knows nothing about `shop`: copy the
folder as it is. `Shop.Api` is a whole service that uses it.

```csharp
builder.Services.AddSqlContract(options =>
{
    options.ConnectionString = …;                 // the account shop_api, never an administrator
    options.Modules.Add("shop");                  // the schema shop_app becomes /api/shop
    options.Person = context => …;                // the id of the signed-in person, or null
});

app.MapSqlContract();
app.MapSqlContractReload("/internal/sql-contract/reload").RequireAuthorization();
app.MapSqlContractDescription("/openapi/shop.json");
```

| In SQL | In the API | In the client |
|---|---|---|
| view `shop_app.orders` | `GET /api/shop/orders`, and `/{id}` when it has `id uniqueidentifier` | `shopOrdersList`, `shopOrdersGet` |
| function `shop_app.orders_by_month(@year, @currency_code)` | `GET /api/shop/orders-by-month?year=2027&currencyCode=PLN` | `shopOrdersByMonth` |
| procedure `shop_app.order_ship(@id, @row_version output)` | `POST /api/shop/order-ship` with `id`, `rowVersion` | `shopOrderShip` |

## Parameters of a procedure

| In SQL | In the request | In the answer |
|---|---|---|
| `@net_price decimal(19, 4)` | required | |
| `@currency_code varchar(10) = 'PLN'` | may be missing, and then the default works | |
| `@row_version binary(8) output` | required | yes |
| `@id uniqueidentifier = null output` | refused | yes |
| `@lines shop_app.order_lines readonly` | a list of objects, or of values when the type has one column | |

Without `output` parameters the answer is `204`.

## Lists

- `status=new`, `createdAtFrom=` (this or later) and `createdAtTo=` (before this), depending on the type of the column.
- `sort`, `desc`, `page` and `pageSize`. The answer is `{ "items": [ … ], "hasMore": true }`, without a total.
- An unknown filter or field is refused, because a misspelled one would quietly show everything.
- Searching in a text needs a function with a parameter.

## Refusals

A number of `throw` becomes a status, as in the table in [application.md](application.md). The text comes in `detail` and the number in `dbError`. `throw` has
no field, so when the form needs one, the front end keeps a map from the number to the field.

What does not fit the type of a parameter is refused before the database is asked, and there `errors` has the name of the field.

## When it does not load

A new service stops, a running one keeps the previous API. All the problems are listed at once:

| Text | Repair |
|---|---|
| its text is not visible, so defaults are not known | `grant view definition` on the schema |
| a function has to be inline | `returns table as return (…)`, or move the helper to the schema with the tables |
| has the type …, which is not supported | known ones: `uniqueidentifier`, texts, `date`, `datetime2`, `datetimeoffset`, `decimal`, whole numbers, `bit`, `binary`, `varbinary`, `rowversion`. `float`, `money` and `datetime` are left out on purpose |
| two filters would have the name | rename a column, for example `page` or `sort` |
| made with ansi_nulls or quoted_identifier off | run the file again with both on. `sqlcmd` needs `-I` |

## After a change

1. The body of a procedure: only the migration.
2. Anything else in `shop_app`: `POST /internal/sql-contract/reload`, on each copy of the service.
3. **A column of a table that a view shows:** the view keeps the old type until `sp_refreshview`. See [tables.md](tables.md#changing-a-table).
4. The client, for example with [orval](https://orval.dev) from `/openapi/shop.json`.

`TheApiHasOnlyWhatIsMeantToBePublic` in [`ContractTests`](../templates/api/Shop.Api.Tests/ContractTests.cs) has the list of operations. A new one has to be added
there on purpose, because everything in `shop_app` is public.

## What is not made here

Signing in, files and work in the background are written by hand. When you are about to write an endpoint for an order, stop: a procedure is missing.
