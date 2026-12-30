--liquibase formatted sql

--changeset shop:20270101-01-create-change-log splitStatements:false stripComments:false
--comment: Who changed what, from which value to which. Filled only by triggers.
create table audit.change_log (
    id           bigint           identity not null,
    table_schema sysname          not null,
    table_name   sysname          not null,
    row_id       uniqueidentifier not null,
    before       nvarchar(max),
    after        nvarchar(max),
    actor_id     uniqueidentifier not null,
    changed_at   datetime2(3)     not null constraint df_change_log_changed_at default sysutcdatetime(),
    constraint pk_change_log primary key (id),
    constraint ck_change_log_before check (isjson(before) = 1),
    constraint ck_change_log_after check (isjson(after) = 1)
);
create index ix_change_log_row on audit.change_log (table_schema, table_name, row_id, id);

--rollback drop table audit.change_log;
