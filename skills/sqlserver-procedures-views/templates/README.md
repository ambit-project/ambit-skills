# A small area to copy

`shop` has orders: a table with a policy, two procedures, a view, a report, the history and tests. It is a whole database that works alone.

| File | What it shows |
|---|---|
| [`setup.sql`](setup.sql) | the database and the account of the application, once, by an administrator |
| [`create-schemas`](db/changelog/schemas/20270101-01-create-schemas.sql) | who may use what |
| [`create-orders`](db/changelog/shop/tables/20270101-01-create-orders.sql) | types, constraints with names, indexes |
| [`show-own-orders`](db/changelog/shop/tables/20270101-02-show-own-orders.sql) | the policy |
| [`order_create`](db/changelog/shop/procedures/shop_app.order_create.sql) | values from a form, and the id of the new row |
| [`order_ship`](db/changelog/shop/procedures/shop_app.order_ship.sql) | the lock, the version, and a change of state that works once |
| [`orders`](db/changelog/shop/views/shop_app.orders.sql) | a list, without a condition on the person |
| [`orders_by_month`](db/changelog/shop/functions/shop_app.orders_by_month.sql) | a report in one query |
| [`orders_log`](db/changelog/shop/triggers/shop.orders_log.sql) | the history, also of rows that go to somebody else |
| [`tests`](tests) | each refusal, with the account of the application |
| [`api`](api) | the HTTP API made from `shop_app`: the library, a service and its tests |

Copy `db/` and `setup.sql`, and `api/` when the application is in .NET. Leave `App.SqlContract` as it is. Then rename `shop`, `order`, the ids after `--changeset`, and the dates in the names of files.
`auth.user_permissions` is only here so that the templates work alone. A real system has accounts and roles.
