# Views and functions

| Need | Use |
|---|---|
| a list, a single row, a dictionary | a view |
| a value that changes the inside of the query: a year, a day | an inline function |

Patterns: [`orders`](../templates/db/changelog/shop/views/shop_app.orders.sql) and
[`orders_by_month`](../templates/db/changelog/shop/functions/shop_app.orders_by_month.sql).

## Views

- Name the columns. A view with `select *` keeps the columns from the day it was made, and after a change of the table shows wrong ones.
- `id`, and `row_version` when a procedure will ask for it.
- `left join` to things that may be missing.
- No `order by`. SQL Server refuses it in a view, and `top (100) percent` does not make it work.
- A new column goes at the end. It is easier to see in a review that nothing else has changed.

## Functions

- `returns table as return` with one query. The optimizer puts it into the query that asks, with its filters.
- A function cannot write and cannot `throw`. A wrong parameter gives no rows, and the check belongs to the application.
- Functions are created before views, so they read tables.

## Reports

Steps in `with`, each with one job: a calendar with every month, the numbers, then window functions. Without the calendar a month with no sales
would be missing, and `lag` would compare the wrong ones.

- Leave the column alone: `created_at >= @from and created_at < @to`. `year(created_at) = 2027` reads the whole table.
- `nullif(x, 0)` guards a division, and `int / int` cuts the fraction, so multiply by `1.0` first.
- Months are in UTC in the example. For another zone use `at time zone` on the limits, not on the column.

`generate_series` and `datetrunc` need SQL Server 2022.

## Searching

`like @text + '%'` uses an index, `like '%' + @text + '%'` reads everything. For a large table there is full-text search. In both, `%`, `_` and
`[` typed by a person are wildcards, so put `escape` and a backslash before them.
