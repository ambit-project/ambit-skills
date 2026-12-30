---
name: sqlserver-procedures-views
description: How to write tables, procedures, views and functions when the rules live in SQL Server and the application only calls them. Use for every change of a schema kept in Liquibase, for a new operation, list, report or column, for row-level security, for a history of changes, for an HTTP API made from the database, and for an error number 51xxx.
---

# Procedures and views in SQL Server

A write is a procedure, a read is a view or an inline function. The application signs in with an account that has no right to any table, so
nothing can go around the rules.

The examples are in [templates](templates/README.md): a small area `shop` with orders, which is a whole database. A test installs it in SQL
Server 2022 and 2025 and uses it, so copy from there and not from memory. In your project keep the rules, and use its own names.

Read more only when you need it:

| Before you | Read |
|---|---|
| add or change a table, a column, an index | [tables.md](references/tables.md) |
| write a procedure or a refusal | [procedures.md](references/procedures.md) |
| write a list, a search, a report | [views-and-functions.md](references/views-and-functions.md) |
| touch rights, policies or the history | [rights-and-rows.md](references/rights-and-rows.md) |
| make the HTTP API from the database, or change what is public | [api-from-catalog.md](references/api-from-catalog.md) |
| call the database from code written by hand | [application.md](references/application.md) |
| add or delete a file of the changelog | [liquibase.md](references/liquibase.md) |
| write a test | [testing.md](references/testing.md) |
| know the PostgreSQL version of this skill | [from-postgresql.md](references/from-postgresql.md) |

## Where things are

| Schema | What is in it | Who can use it |
|---|---|---|
| `shop`, `auth`, `audit` | tables, triggers, helpers | only the owner, `dbo` |
| `shop_app` | views, functions and procedures for the application | the role `shop_service` |

## Rules

**Files**

1. **Never change a dated file that has already run on another database.** Liquibase refuses a changed one. Add a new file.
2. **Everything else is `create or alter` in its own file with `runOnChange:true`.** Edit it in place. `drop` and `create` would lose the
   grants. Deleting the file does not delete the object, which needs a `drop` in a new dated file.
3. **Say why in `--comment:`.** What it does is visible in the code.

**Writing**

4. **The application writes only through a procedure in `shop_app`,** named `<thing>_<verb>`: `order_ship`, not `order_save` with flags.
5. **The first line is `set nocount, xact_abort on;`.** Without `xact_abort`, some errors end one statement, and the procedure goes on and
   commits the rest.
6. **The permission comes first,** with `auth.require_permission`. It gives back the person, who comes from `session_context`. Never take the
   person from a parameter, because the browser sends parameters.
7. **A parameter with text is longer than its column.** SQL Server cuts a longer value without a word, so with the same length the procedure
   never knows. Then check `len`.
8. **Lock the row and compare its version** before a change: `with (updlock)` inside a transaction, and a column `rowversion`. A missing version
   needs its own question, because `<>` with a null is never true.
9. **`begin transaction` and `commit`, no `try`.** With `xact_abort` every error, also `throw`, undoes everything by itself.
10. **Results in `output` parameters.** On a table with a trigger, `output` in a statement needs `into`.
11. **No SQL put together from texts.** It is open to injection, and it also loses the right to the tables.

**Refusing**

12. **`throw 51001, N'<text for the person>', 1;`** The text is shown as it is, so write what to do.

    | Number | HTTP | When |
    |---|---|---|
    | `510xx` | 400 | a value is wrong |
    | `513xx` | 403 | the person may not do this |
    | `514xx` | 404 | does not exist, or is not visible. Never say which |
    | `519xx` | 409 | the state does not allow it. `51901` is an old version |

    `throw` has no place for the name of a field, so each rule has its own number. The same rule has the same number everywhere.
13. **The table defends itself too,** with `not null`, `check`, `unique` and foreign keys. All constraints have names.

**Reading**

14. **A list is a view. A question that needs a parameter is an inline function:** `returns table as return (…)`. The optimizer sees through it.
    Not a function with `begin … end`, and not a scalar one for each row.
15. **Raw values:** no `format`, no `select *`. A row that can be edited has `id` and `row_version`.
16. **No `nolock`.** It returns rows twice or not at all. `read_committed_snapshot` gives reading that does not wait.

**Who sees what**

17. **Which rows a person sees is a security policy on the table,** never a `where` in each view.
18. **A policy also hides rows from triggers.** `inserted` and `deleted` are filtered like the table. A trigger that writes the history runs as a
    user whom the policy lets through, or the history has holes.
19. **A trigger works on many rows at once.** Join `inserted` and `deleted`, never read one row into variables.

## Order of work

1. Look for what is already there, and copy the shape of the procedure most like yours.
2. A table or a column in a new dated file, with constraints and indexes for the queries you are going to write. Then the policy.
3. The columns in the trigger of history.
4. The procedure, then the view or the function.
5. A test with the account of the application: it works, each refusal with its number, an old version, somebody else's row.
6. Migrations twice on the same database. The second time has to run nothing.

## Before you finish

- [ ] No dated file that has run somewhere else is different.
- [ ] Nothing in `shop_app` that the application should not call. With the API from the catalog, all of it is public.
- [ ] The procedure asks for a permission, locks, checks the version, and refuses with a number from the right group.
- [ ] The history knows the new column, or it is a secret and is left out on purpose.
- [ ] There is a test for each refusal, not only for success.
