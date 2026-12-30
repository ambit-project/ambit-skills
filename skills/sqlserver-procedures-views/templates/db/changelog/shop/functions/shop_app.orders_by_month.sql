--liquibase formatted sql

--changeset shop:function-shop-app-orders-by-month runOnChange:true splitStatements:false stripComments:false
--comment: Each month of a year, compared with the one before. Months are in UTC.
create or alter function shop_app.orders_by_month (@year smallint, @currency_code varchar(3))
    returns table
as
return
    with months as (
        -- Every month, also one without orders. Without it lag() would compare March with January.
        select datefromparts(@year, m.value, 1) as month
        from generate_series(1, 12) as m
    ), sold as (
        select datetrunc(month, o.created_at) as month, count(*) as orders_count, sum(o.net_price) as net_total
        from shop.orders as o
        -- The column is left alone, so the index on created_at can be used.
        where o.created_at >= datefromparts(@year, 1, 1) and o.created_at < datefromparts(@year + 1, 1, 1)
          and o.currency_code = @currency_code
        group by datetrunc(month, o.created_at)
    )
    select m.month, coalesce(s.orders_count, 0) as orders_count, coalesce(s.net_total, 0) as net_total,
           coalesce(s.net_total, 0) - lag(coalesce(s.net_total, 0)) over (order by m.month) as change_from_previous
    from months as m
    left join sold as s on s.month = m.month;
