# Skills for SQL procedures

Two skills for [Claude Code](https://claude.com/claude-code) that teach it to keep the rules of an application in the database: **a write is a
procedure, a read is a view.** The application calls them and has no right to any table.

| Skill | For | Where its examples come from |
|---|---|---|
| [`postgres-procedures-views`](skills/postgres-procedures-views/SKILL.md) | PostgreSQL 18 | [Ambit Studio](https://github.com/ambit-project/ambit.studio.app), a small CRM. It also makes its HTTP API from the views and procedures |
| [`sqlserver-procedures-views`](skills/sqlserver-procedures-views/SKILL.md) | SQL Server 2022 and 2025 | its own templates, with a library that makes the HTTP API in ASP.NET Core |

Both have rules with a reason for each, details that are read only when needed, and a small area `shop` to copy: a table where a person sees only their
own rows, procedures with refusals, a view, the history of changes and tests. An HTTP API is made from it, without endpoints written by hand.

## Install

For one project, inside its folder:

```bash
git clone --depth 1 https://github.com/ambit-project/ambit-skills /tmp/ambit-skills
mkdir -p .claude/skills
cp -r /tmp/ambit-skills/skills/sqlserver-procedures-views .claude/skills/
```

For all your projects copy it to `~/.claude/skills/` instead. Take only the one for your database. Claude Code then uses it by itself when a
task concerns the database. For example:

> Add a procedure that cancels an order. Only a new order can be cancelled, and the person has to give a reason.

## What you should know first

- The rules are strict on purpose. When your project does something differently, write it in its `CLAUDE.md`, which is more important.
- Rules in the database need tests on a real database. The skills ask for them.
- It is not for a product that has to run on several databases.

## Change something

- **SQL Server:** here. `scripts/test-sqlserver.sh` installs the templates in a new container, twice, and uses them. It needs only Docker, and
  accepts the licence of SQL Server for tests.
- **PostgreSQL:** in [Ambit Studio](https://github.com/ambit-project/ambit.studio.app), where tests guard it. Here is a copy, made with
  `scripts/copy-postgres.sh`. The file `SOURCE` says from which commit.
- `scripts/check-links.py` looks for broken links.

## License

[MIT](LICENSE)
