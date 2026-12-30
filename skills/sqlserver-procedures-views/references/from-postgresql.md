# If you know the PostgreSQL version

The [other skill](https://github.com/ambit-project/ambit-skills/blob/main/skills/postgres-procedures-views/SKILL.md) has the same idea. This is what differs.

| | PostgreSQL | SQL Server |
|---|---|---|
| rights inside a procedure | `security definer` and a fixed `search_path` | the same owner of schemas |
| policy and the owner | needs `force` | always works, also for an administrator |
| **policy and triggers** | `old` and `new` are always there | `inserted` and `deleted` are filtered |
| trigger | may run for each row | always once for a statement |
| version of a row | `xmin` | a column `rowversion` |
| refusal | `errcode = 'U1001', column = 'name'` | `throw 51001`, without a field |
| after an error | the transaction is undone | only with `xact_abort on` |
| a parameter that is too long | `text` has no limit | cut without a word |
| reading while somebody writes | does not wait | does not wait after `read_committed_snapshot on` |
| the person | `set_config('app.actor_id', …, true)`, for a transaction | `sp_set_session_context`, for a connection |
| overlapping periods | `exclude using gist` | `updlock, holdlock` in the procedure |
| null in a unique index | many | one |
| size of letters | matters | usually does not |
| types of a view after a change of the table | the change is refused until the view is dropped | the view keeps the old ones until `sp_refreshview` |
| the API from the catalog | also pages after a cursor, and searching by a comment on a column | pages by number, and a function for searching |
| new parameters of a procedure | a second procedure appears | the procedure changes |
| a function with a parameter | `language sql stable` | an inline function |
