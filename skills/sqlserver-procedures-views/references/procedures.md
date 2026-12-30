# Procedures

One procedure is one thing that a person does.

| When | Pattern |
|---|---|
| add | [`order_create`](../templates/db/changelog/shop/procedures/shop_app.order_create.sql) |
| change the state | [`order_ship`](../templates/db/changelog/shop/procedures/shop_app.order_ship.sql) |
| a step for others | [`require_permission`](../templates/db/changelog/auth/procedures/auth.require_permission.sql) |

## Order inside

1. `set nocount, xact_abort on;`
2. **Permission,** and the person from it.
3. **Values from the form:** `nullif(trim(@name), N'')`, the length, the range.
4. `begin transaction;`
5. **Lock** the row with `updlock`, in one `select` that also reads what the rules need.
6. **It does not exist, an old version, a wrong state,** in this order.
7. **Write,** and read the new version into the `output` parameter.
8. `commit;`

When nothing has changed, `commit` and `return` before the update. Any update gives a new `rowversion`, also one that writes the same values.

## Transactions

`throw` with `xact_abort on` undoes the transaction, also one that the caller has begun. So a procedure called by another needs nothing
special: the inner `commit` only lowers a counter, and an error undoes all of it.

There is one exception. **T-SQL that catches the error itself has to clean up,** because the transaction is still there and can only be undone:

```sql
begin catch
    if @@trancount > 0 rollback;
    throw;
end catch;
```

An application does not have to, unless it began the transaction.

## Parameters

- `@id uniqueidentifier = null output` only comes back. `@row_version binary(8) output` goes in and comes back.
- Types of the table, but longer for text: `nvarchar(4000)` for `nvarchar(200)`.
- Many rows: a table type with `readonly`, and one statement for all of them. No cursors.

## Two people at once

- `updlock` makes the second one wait, and then read the row as the first has left it.
- With `read_committed_snapshot`, a `select` without the hint does **not** wait and sees the row from before. So every reading that decides about
  a write has the hint.
- "Is there already one like this?" needs a unique index too. Ask, to give a good text, and let the index stop the second of two people.
- Two tables: always the same one first.

## Do not

- `merge`. Without `holdlock` two people at once break it, and separate `update` and `insert` are easier to read.
- `try … catch` that swallows an error or changes its number.
- `raiserror`. It does not end the procedure, even with `xact_abort`.
