--liquibase formatted sql

--changeset shop:trigger-shop-orders-log runOnChange:true splitStatements:false stripComments:false
--comment: The history of orders. The columns are listed, so a new one has to be added here, unless it is a secret.
create or alter trigger shop.orders_log on shop.orders
    with execute as 'history_writer'
    after insert, update, delete
as
begin
    set nocount on;

    -- A trigger runs once for a statement, so inserted and deleted may have many rows, or none.
    if not exists (select 1 from inserted) and not exists (select 1 from deleted)
        return;
    declare @actor_id uniqueidentifier = try_convert(uniqueidentifier, session_context(N'actor_id'));
    if @actor_id is null
        throw 50001, N'No actor in this session.', 1;

    insert into audit.change_log (table_schema, table_name, row_id, before, after, actor_id)
    select N'shop', N'orders', coalesce(n.id, o.id),
           case when o.id is not null then (
               select o.customer_name, o.owner_id, o.net_price, o.currency_code, o.status, o.shipped_at
               for json path, without_array_wrapper) end,
           case when n.id is not null then (
               select n.customer_name, n.owner_id, n.net_price, n.currency_code, n.status, n.shipped_at
               for json path, without_array_wrapper) end,
           @actor_id
    from inserted as n
    full join deleted as o on o.id = n.id
    -- "except" treats two nulls as the same, so a row in which nothing has changed leaves no entry.
    where exists (
        select n.id, n.customer_name, n.owner_id, n.net_price, n.currency_code, n.status, n.shipped_at
        except
        select o.id, o.customer_name, o.owner_id, o.net_price, o.currency_code, o.status, o.shipped_at
    ) or n.id is null;
end;
