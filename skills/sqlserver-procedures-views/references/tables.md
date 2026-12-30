# Tables

Pattern: [create-orders](../templates/db/changelog/shop/tables/20270101-01-create-orders.sql).

## Types

| For | Type | Why |
|---|---|---|
| key | `uniqueidentifier default newsequentialid()` | in order, so the clustered index does not break into pieces as with `newid()` |
| moment | `datetime2(3) default sysutcdatetime()` | in UTC. `datetime` rounds to 3 milliseconds, and `getdate()` is the time of the server |
| day | `date` | a day of an invoice has no hour |
| amount | `decimal(19, 4)` with `currency_code varchar(3)` | exact. `float` is not, and `money` loses digits when it is divided |
| text of people | `nvarchar(n)` | names in every alphabet |
| code | `varchar(n)` with a `check` | plain letters |
| version | `rowversion` | changes with every update by itself |

`nvarchar(max)` only for long texts, and for JSON in the history. What a query has to read is a column.

## What surprises

- **A unique index takes only one null.** For a value that may be missing: `create unique index … where tax_id is not null`.
- **Texts are compared without the size of letters** in the usual collation, so `check (status in ('new'))` lets `NEW` in. A procedure writes
  the value itself, as [`order_create`](../templates/db/changelog/shop/procedures/shop_app.order_create.sql) does with `upper`.
- **There is no constraint against overlapping periods.** The procedure looks for one `with (updlock, holdlock)` and then inserts. The hints
  lock also the gap where a new row could come.
- **A foreign key has no index** until you make one.

## Constraints and indexes

Names: `pk_`, `fk_`, `ck_`, `ux_`, `ix_` and `df_` for a default. Without a name SQL Server invents a different one in each database, and a
later `drop constraint` cannot be written.

An index is for a query that exists:

| Query | Index |
|---|---|
| things of a person | `(owner_id, id)`, and then the policy uses it too |
| a report over a period | `(created_at) include (net_price, currency_code, owner_id)` |
| only open ones | `(owner_id) where status = 'new'` |

An index with `where` works only when `quoted_identifier` is on. Liquibase has it on, `sqlcmd` needs `-I`.

## Changing a table

In a new file: add the column with a default or as null, correct old rows, then `alter column … not null`. SQL Server checks the whole batch
before it runs, so a statement that uses a column added above it needs `exec (N'…')`.

**A view remembers the types of its columns.** After `alter column` it still says the old ones, and an API made from the catalog believes it. In the same file, for
each view and function that shows the column:

```sql
-- In a new database the view is not there yet.
if object_id(N'shop_app.orders') is not null exec sp_refreshview N'shop_app.orders';
```

For an inline function it is `sp_refreshsqlmodule`.
