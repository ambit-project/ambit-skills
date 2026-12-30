--liquibase formatted sql

--changeset shop:20270101-01-create-schemas splitStatements:false stripComments:false
--comment: Tables are in auth, audit and shop. Whatever is in shop_app is open to the service.
-- "create schema" has to be alone in its batch, so each one gets its own with exec.
exec (N'create schema auth authorization dbo');
exec (N'create schema audit authorization dbo');
exec (N'create schema shop authorization dbo');
exec (N'create schema shop_app authorization dbo');

-- On the schema, so a new view or procedure needs no grant. The tables have the same owner, dbo, and then SQL Server does
-- not ask about rights to them. So the service can use a table through a procedure, and not directly.
create role shop_service authorization dbo;
grant select, execute on schema::shop_app to shop_service;
-- The API is made from the catalog, and defaults of parameters are only in the text of a procedure.
grant view definition on schema::shop_app to shop_service;
alter role shop_service add member shop_api;

-- Nobody can sign in as this user. Triggers of history run as it, so that a policy does not hide rows from them.
create user history_writer without login;

--rollback drop user history_writer;
--rollback alter role shop_service drop member shop_api;
--rollback revoke select, execute, view definition on schema::shop_app from shop_service;
--rollback drop role shop_service;
--rollback drop schema shop_app;
--rollback drop schema shop;
--rollback drop schema audit;
--rollback drop schema auth;
