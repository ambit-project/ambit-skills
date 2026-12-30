--liquibase formatted sql

--changeset shop:procedure-shop-app-order-ship runOnChange:true splitStatements:false stripComments:false
--comment: The order has left. This happens once.
create or alter procedure shop_app.order_ship
    @id uniqueidentifier,
    @row_version binary(8) output
as
begin
    set nocount, xact_abort on;

    declare @actor_id uniqueidentifier, @current binary(8), @status varchar(20);
    exec auth.require_permission 'shop.manage', @actor_id output;

    begin transaction;

    -- The lock holds until the commit, so nobody can change the row after this check.
    select @current = o.row_version, @status = o.status from shop.orders as o with (updlock) where o.id = @id;
    if @current is null
        throw 51401, N'This order does not exist.', 1;
    -- A comparison with null is never true, so a missing version needs its own question.
    if @row_version is null or @row_version <> @current
        throw 51901, N'Someone changed this order in the meantime. Reload it and try again.', 1;
    if @status <> 'new'
        throw 51910, N'This order has already been shipped.', 1;

    update shop.orders set status = 'shipped', shipped_at = sysutcdatetime() where id = @id;
    select @row_version = o.row_version from shop.orders as o where o.id = @id;

    commit;
end;
