# Tests

The names in a procedure are checked only when it runs, so every procedure has a test, on a real SQL Server made from the changelog.

Pattern: [`2-orders.sql`](../templates/tests/2-orders.sql), plain T-SQL run with `sqlcmd -b -I`. The same can be written in any language.

## With the account of the application

Sign in as `shop_api`, never as `sa`. An administrator has a right to everything, so a missing grant or a table left open would not be noticed.
The administrator only prepares people, and at the end reads the history.

## A refusal

```sql
begin try exec shop_app.order_create N' ', 10; throw 60002, N'No name was accepted.', 1; end try
begin catch if @@trancount > 0 rollback; if error_number() <> 51001 throw; end catch;
```

The `throw 60002` is for when the procedure did not refuse. The number is different from the expected one, so the `catch` lets it out.

## What to test in a procedure

- [ ] it works, seen through the view
- [ ] each refusal with its number
- [ ] an old version, and no version at all
- [ ] somebody else's row, and a person without the permission
- [ ] no person
- [ ] the table itself is closed: error `229`
- [ ] the history: what was before, what is after, and who. Also when the row goes to somebody else
- [ ] many rows in one statement, when there is a trigger

## Two people at once

Two connections. The first begins a transaction, calls the procedure and waits a few seconds. The second calls it in the meantime, and has to
get `51901` after the first commits.

## The API

When it is made from the catalog, test what SQL cannot show: the list of public operations, a default, a refusal as a status, and two people one after another on
the same connections. Pattern: [`Shop.Api.Tests`](../templates/api/Shop.Api.Tests/OrdersTests.cs).

## Migrations

Run them twice. The second time Liquibase has to say `Run: 0`.
