--liquibase formatted sql

--changeset shop:view-shop-app-orders runOnChange:true splitStatements:false stripComments:false
--comment: Orders that the person may see. The policy of the table decides, so there is no condition here.
create or alter view shop_app.orders
as
select o.id, o.customer_name, o.owner_id, o.net_price, o.currency_code, o.status, o.shipped_at, o.created_at, o.row_version
from shop.orders as o;
