--liquibase formatted sql

--changeset studio:function-auth-internal-names-of runOnChange:true splitStatements:false stripComments:false
--comment: Names of people for the history. There are no accounts here, so there are no names. With accounts, give the names of
--comment: those whose ids are among the values, as {"id": "name"}.
set local role app_owner;

create or replace function auth_internal.names_of(variadic p_values jsonb[]) returns jsonb
    language sql
    immutable
    set search_path = pg_catalog, pg_temp
as $$
    select null::jsonb
$$;

reset role;
