# Liquibase

## Two kinds of files

| | `schemas/`, `tables/` | `functions/`, `procedures/`, `views/`, `triggers/` |
|---|---|---|
| Name | `<yyyymmdd>-<nn>-<what>.sql` | `<schema>.<object>.sql` |
| Runs | once | again after each change |
| Change it later | never | in place |
| Inside | `create table`, `alter table`, a policy | one `create or alter`, and nothing after it |

Header of the first kind, and of the second:

```sql
--changeset shop:20270115-01-add-tags splitStatements:false stripComments:false
--changeset shop:procedure-shop-app-order-ship runOnChange:true splitStatements:false stripComments:false
```

`splitStatements:false` sends the file as one batch, so semicolons in a body are safe. `go` is a word of `sqlcmd` and not of T-SQL, so it does not
work here.

## One file is one batch

- `create schema`, `create function` and `create security policy` want a batch of their own. In a file with more statements put them in
  `exec (N'…')`, with doubled quotes.
- The whole batch is checked first. A statement that uses a **column** added above it, or a schema created above it, fails before anything runs.
  Put it in `exec` too.
- After `create or alter procedure` everything to the end of the file is its body. A `grant` below would become a part of it.

One file is one transaction. When something fails, nothing of it stays.

## Order

[`changelog.yaml`](../templates/db/changelog.yaml) lists the folders. Files in a folder run in the order of their names. A new folder has to be added
there. Procedures may call each other in any order, because names are looked for when they run. Functions and views have to find what they use.

## Traps

- **An edited dated file** stops the migrations on every other database, because its checksum is different.
- **A deleted file** leaves its object in every database.
- **A renamed file** of an object keeps its id, so nothing happens. A changed id makes it run again, which is safe for `create or alter`.
- Migrations sign in as an administrator of the database, the application never does.
