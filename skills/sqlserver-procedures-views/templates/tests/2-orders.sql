-- As the service. Each check throws when something is different, and sqlcmd -b then ends with an error.
set nocount on;
declare @anna uniqueidentifier = '00000000-0000-0000-0000-00000000000a', @piotr uniqueidentifier = '00000000-0000-0000-0000-00000000000b',
        @ewa uniqueidentifier = '00000000-0000-0000-0000-00000000000c', @jan uniqueidentifier = '00000000-0000-0000-0000-00000000000d';
declare @id uniqueidentifier, @version binary(8), @old binary(8), @long nvarchar(300) = replicate(N'x', 201), @found int;

-- It works.
exec sp_set_session_context N'actor_id', @anna;
exec shop_app.order_create N' Oak ', 10.5, @id = @id output;
select @version = o.row_version from shop_app.orders as o where o.id = @id and o.customer_name = N'Oak' and o.currency_code = 'PLN';
if @version is null throw 60001, N'The order is not on the list.', 1;

-- Wrong values.
begin try exec shop_app.order_create N' ', 10; throw 60002, N'No name was accepted.', 1; end try
begin catch if error_number() <> 51001 throw; end catch;
begin try exec shop_app.order_create @long, 10; throw 60003, N'A long name was accepted.', 1; end try
begin catch if error_number() <> 51001 throw; end catch;
begin try exec shop_app.order_create N'Oak', 0; throw 60004, N'No price was accepted.', 1; end try
begin catch if error_number() <> 51002 throw; end catch;
begin try exec shop_app.order_create N'Oak', 10, 'GBP'; throw 60005, N'A currency was accepted.', 1; end try
begin catch if error_number() <> 51003 throw; end catch;

-- Somebody else's order does not exist, and a manager sees it.
exec sp_set_session_context N'actor_id', @piotr;
if exists (select 1 from shop_app.orders where id = @id) throw 60006, N'Piotr sees the order of Anna.', 1;
begin try exec shop_app.order_ship @id, @version output; throw 60007, N'Piotr has shipped it.', 1; end try
begin catch if @@trancount > 0 rollback; if error_number() <> 51401 throw; end catch;
exec sp_set_session_context N'actor_id', @ewa;
if not exists (select 1 from shop_app.orders where id = @id) throw 60008, N'Ewa does not see the order.', 1;

-- Without the permission, and without a person.
exec sp_set_session_context N'actor_id', @jan;
begin try exec shop_app.order_create N'Oak', 10; throw 60009, N'Jan has added an order.', 1; end try
begin catch if error_number() <> 51300 throw; end catch;
begin try exec shop_app.order_ship @id, @version output; throw 60010, N'Jan has shipped it.', 1; end try
begin catch if error_number() <> 51300 throw; end catch;
exec sp_set_session_context N'actor_id', null;
begin try exec shop_app.order_create N'Oak', 10; throw 60011, N'Nobody has added an order.', 1; end try
begin catch if error_number() <> 50001 throw; end catch;

-- Once, and only with the version that the person has seen.
exec sp_set_session_context N'actor_id', @anna;
set @old = @version;
exec shop_app.order_ship @id, @version output;
if @version = @old throw 60012, N'The version is the same.', 1;
begin try exec shop_app.order_ship @id, @old output; throw 60013, N'An old version was accepted.', 1; end try
begin catch if @@trancount > 0 rollback; if error_number() <> 51901 throw; end catch;
set @old = null;
begin try exec shop_app.order_ship @id, @old output; throw 60014, N'No version was accepted.', 1; end try
begin catch if @@trancount > 0 rollback; if error_number() <> 51901 throw; end catch;
begin try exec shop_app.order_ship @id, @version output; throw 60015, N'It was shipped twice.', 1; end try
begin catch if @@trancount > 0 rollback; if error_number() <> 51910 throw; end catch;

-- The report has all months, and only orders that the person sees.
declare @year smallint = year(sysutcdatetime());
select @found = count(*) from shop_app.orders_by_month(@year, 'PLN');
if @found <> 12 throw 60016, N'There are not twelve months.', 1;
if (select sum(net_total) from shop_app.orders_by_month(@year, 'PLN')) < 10.5 throw 60017, N'The report is empty.', 1;
exec sp_set_session_context N'actor_id', @piotr;
if (select sum(net_total) from shop_app.orders_by_month(@year, 'PLN')) <> 0 throw 60018, N'Piotr sees the sales of Anna.', 1;

-- The tables are closed.
begin try exec (N'select 1 from shop.orders'); throw 60019, N'The service reads a table.', 1; end try
begin catch if error_number() <> 229 throw; end catch;
begin try exec (N'select 1 from audit.change_log'); throw 60020, N'The service reads the history.', 1; end try
begin catch if error_number() <> 229 throw; end catch;
print 'orders: ok';
