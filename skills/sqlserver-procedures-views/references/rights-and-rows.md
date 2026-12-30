# Rights, rows and history

## Rights

[`create-schemas`](../templates/db/changelog/schemas/20270101-01-create-schemas.sql) gives the role `shop_service` `select` and `execute` on the schema
`shop_app`, and `view definition`, which the API needs to see defaults of parameters. There are no other grants, also not for a new object.

A procedure can use tables that its caller cannot, because all the schemas have the same owner. This is called an ownership chain. It breaks:

- in SQL made from texts, which runs with the rights of the caller,
- when a schema has another owner, or a table is in another database.

The account of the application is made by [`setup.sql`](../templates/setup.sql), run by an administrator. Its password is not in the
changelog. It is in no role such as `db_datareader`, which would open the tables.

## The person

The application sets the person for the connection, and the procedures read `session_context(N'actor_id')`. See
[application.md](application.md).

## Rows

Pattern: [`show-own-orders`](../templates/db/changelog/shop/tables/20270101-02-show-own-orders.sql), a function and a policy with a
`filter predicate`.

- It works for everybody, **also for `dbo` and an administrator.** An empty table in Management Studio is often only a policy.
- A row that is not visible cannot be changed, so a procedure answers "does not exist". This is right.
- A filter does not stop writing a row that the person will not see. The procedures decide about this.
- After a row is given to somebody else, its new version cannot be read, so the `output` parameter stays as it was. Set it to null first.
- The function has `schemabinding`, and while the policy uses it, it cannot be altered. A change is a new dated file: drop the policy, alter the
  function, create the policy.
- A unique index sees all rows, also hidden ones.

## The history

Pattern: [`orders_log`](../templates/db/changelog/shop/triggers/shop.orders_log.sql).

**The trap:** a policy filters `inserted` and `deleted` too. When Anna gives her order to Piotr, whose orders she does not see, a plain trigger finds one
row in `deleted` and none in `inserted`, and writes that the order was deleted. A row added for somebody else leaves no trace at all.

So the trigger is `with execute as 'history_writer'`, a user `without login`, and the function of the policy lets this user see everything. The person is
still in `session_context`. Nobody can sign in as this user, and the application may not impersonate it.

- Columns are listed, with a secret left out. A test or a review has to notice a new column.
- `exists (select n.… except select o.…)` leaves out rows in which nothing has changed, and treats nulls well.
- A change without a person is refused with `50001`, also in a migration. Set `actor_id` there.
- A temporal table (`system_versioning`) is another way. It keeps every version, but not who made it, unless the table has a column for that.
