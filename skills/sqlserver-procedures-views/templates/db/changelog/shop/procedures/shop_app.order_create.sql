--liquibase formatted sql

--changeset shop:procedure-shop-app-order-create runOnChange:true splitStatements:false stripComments:false
--comment: A new order. It belongs to the person who adds it.
create or alter procedure shop_app.order_create
    @customer_name nvarchar(4000),
    @net_price decimal(19, 4),
    @currency_code varchar(10) = 'PLN',
    @id uniqueidentifier = null output
as
begin
    set nocount, xact_abort on;

    declare @actor_id uniqueidentifier;
    exec auth.require_permission 'shop.manage', @actor_id output;

    -- The parameter is longer than the column, because SQL Server cuts what is too long without a word.
    set @customer_name = nullif(trim(@customer_name), N'');
    if @customer_name is null or len(@customer_name) > 200
        throw 51001, N'Enter a customer, with at most 200 characters.', 1;
    if @net_price is null or @net_price not between 0.01 and 999999999999
        throw 51002, N'Enter a price from 0.01 to 999 999 999 999.', 1;
    if @currency_code is null or @currency_code not in ('PLN', 'EUR', 'USD')
        throw 51003, N'Choose PLN, EUR or USD.', 1;

    -- "output" without "into" is refused on a table with a trigger.
    declare @added table (id uniqueidentifier not null);
    insert into shop.orders (customer_name, owner_id, net_price, currency_code)
    output inserted.id into @added
    values (@customer_name, @actor_id, @net_price, upper(@currency_code));
    select @id = a.id from @added as a;
end;
