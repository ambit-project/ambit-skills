-- As an administrator, after 2-orders.sql.
set nocount on;
declare @found nvarchar(max);
select @found = string_agg(concat(coalesce(json_value(c.before, '$.status'), '-'), '>', json_value(c.after, '$.status')), ' ') within group (order by c.id)
from audit.change_log as c
where c.row_id = (select top (1) x.row_id from audit.change_log as x order by x.id);
if @found is null or @found <> N'->new new>shipped' throw 60030, @found, 1;

exec sp_set_session_context N'actor_id', '00000000-0000-0000-0000-00000000000c';
declare @before int = (select count(*) from audit.change_log);
update shop.orders set status = status;
if (select count(*) from audit.change_log) <> @before throw 60031, N'Nothing has changed, and there is an entry.', 1;

-- Many rows in one statement, and the policy works also for the administrator.
insert into shop.orders (customer_name, owner_id, net_price, currency_code)
select concat(N'Many ', s.value), '00000000-0000-0000-0000-00000000000c', 1, 'EUR' from generate_series(1, 3) as s;
if (select count(*) from audit.change_log) <> @before + 3 throw 60032, N'Not every row has an entry.', 1;

-- Ewa gives an order to Anna, and Anna gives it to Piotr, whose orders she does not see. It is one change, not a deleted row.
declare @given uniqueidentifier = (select o.id from shop.orders as o where o.customer_name = N'Many 1');
update shop.orders set owner_id = '00000000-0000-0000-0000-00000000000a' where id = @given;
exec sp_set_session_context N'actor_id', '00000000-0000-0000-0000-00000000000a';
update shop.orders set owner_id = '00000000-0000-0000-0000-00000000000b' where id = @given;
if exists (select 1 from shop.orders where id = @given) throw 60035, N'Anna still sees the order of Piotr.', 1;
if not exists (
    select 1 from audit.change_log as c
    where c.row_id = @given and c.actor_id = '00000000-0000-0000-0000-00000000000a'
      and json_value(c.before, '$.owner_id') like '%A' and json_value(c.after, '$.owner_id') like '%B'
) throw 60036, N'The history does not say who has the order now.', 1;

exec sp_set_session_context N'actor_id', null;
if exists (select 1 from shop.orders) throw 60033, N'The policy does not work for the administrator.', 1;
begin try
    insert into shop.orders (customer_name, owner_id, net_price, currency_code) values (N'X', newid(), 1, 'EUR');
    throw 60034, N'A change by nobody was accepted.', 1;
end try
begin catch if @@trancount > 0 rollback; if error_number() <> 50001 throw; end catch;
print 'history: ok';
