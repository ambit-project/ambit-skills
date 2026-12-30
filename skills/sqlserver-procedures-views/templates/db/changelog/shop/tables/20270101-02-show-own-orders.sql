--liquibase formatted sql

--changeset shop:20270101-02-show-own-orders splitStatements:false stripComments:false
--comment: Which orders a person sees. It works in every view, function and procedure, and also for the owner of the tables.
-- A policy also hides rows in the tables "inserted" and "deleted" of a trigger. Without history_writer, an order given to somebody else
-- would look like a deleted one.
-- A policy needs a function in one statement that is bound to its tables. Each in its own batch.
exec (N'
create function shop.can_see_order (@owner_id uniqueidentifier)
    returns table
    with schemabinding
as
return
    select 1 as allowed
    where @owner_id = try_convert(uniqueidentifier, session_context(N''actor_id''))
       or user_name() = N''history_writer''
       or exists (
           select 1 from auth.user_permissions as p
           where p.user_id = try_convert(uniqueidentifier, session_context(N''actor_id'')) and p.permission = ''shop.all''
       )');
exec (N'
create security policy shop.orders_visible
    add filter predicate shop.can_see_order(owner_id) on shop.orders
    with (state = on)');

--rollback drop security policy shop.orders_visible;
--rollback drop function shop.can_see_order;
