--liquibase formatted sql

--changeset shop:20270101-01-create-orders splitStatements:false stripComments:false
--comment: Orders of customers. A person sees their own, and who has shop.all sees all of them.
create table shop.orders (
    id            uniqueidentifier not null constraint df_orders_id default newsequentialid(),
    customer_name nvarchar(200)    not null,
    owner_id      uniqueidentifier not null,
    net_price     decimal(19, 4)   not null,
    currency_code varchar(3)       not null,
    status        varchar(20)      not null constraint df_orders_status default 'new',
    shipped_at    datetime2(3),
    created_at    datetime2(3)     not null constraint df_orders_created_at default sysutcdatetime(),
    row_version   rowversion       not null,
    constraint pk_orders primary key (id),
    constraint ck_orders_customer_name check (customer_name = trim(customer_name) and customer_name <> N''),
    constraint ck_orders_net_price check (net_price > 0),
    constraint ck_orders_currency_code check (currency_code in ('PLN', 'EUR', 'USD')),
    constraint ck_orders_status check (status in ('new', 'shipped')),
    -- Both or neither.
    constraint ck_orders_shipped check (
        (status = 'shipped' and shipped_at is not null) or (status <> 'shipped' and shipped_at is null))
);
create index ix_orders_owner on shop.orders (owner_id, id);
create index ix_orders_created on shop.orders (created_at) include (net_price, currency_code, owner_id);

--rollback drop table shop.orders;
