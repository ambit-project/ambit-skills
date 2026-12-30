# Calling it from an application

In ASP.NET Core the endpoints can be made from the database: [api-from-catalog.md](api-from-catalog.md). It already does all that is below. Read this for
an application in another language, or for the code that you still write by hand. There endpoints stay thin: one endpoint, one procedure.

## The person

Right after a connection is opened, before anything else:

```sql
exec sp_set_session_context @key = N'actor_id', @value = @actor_id, @read_only = 1;
```

- The value comes from the session of the signed-in person, never from the request.
- With `@read_only = 1` nothing can change it until the connection goes back to the pool. There the pool clears it.
- Do it in one place, such as the only method that opens connections. When it is forgotten, procedures answer `50001`, and lists are empty.

## Procedures

- Call with a type of a stored procedure and with names of parameters.
- `row_version` is 8 bytes. In JSON send it as a text in base64, because a number of 64 bits loses digits in JavaScript.
- Do not add a second transaction for one procedure. When two procedures have to succeed together, write a third one that calls them.

## Errors

| Number | HTTP | Text for the person |
|---|---|---|
| `51000`–`51299` | 400 | yes |
| `51300`–`51399` | 403 | yes |
| `51400`–`51499` | 404 | yes |
| `51900`–`51999` | 409 | yes |
| `2601`, `2627` a unique index | 409 | no, a general one |
| `547` a `check` or a foreign key | 400 | no, a general one |
| `1205` a deadlock, `-2` a timeout | 503, may be tried again | no |
| others, also `50001` and `229` | 500 | no |

Texts of SQL Server have names of tables and values, so they go only to the log.

`throw` cannot say which field is wrong. When the form needs it, the application keeps a small map from the number to the field.

## Lists

Filters and sorting of a view are made by the application. Names of columns come from a list in the code, values are always parameters, and pages
have `order by …, id offset … fetch …`.
