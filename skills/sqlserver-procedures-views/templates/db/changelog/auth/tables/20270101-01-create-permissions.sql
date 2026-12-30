--liquibase formatted sql

--changeset shop:20270101-01-create-permissions splitStatements:false stripComments:false
--comment: What each person may do. The smallest version: a real system has accounts and roles here.
create table auth.user_permissions (
    user_id    uniqueidentifier not null,
    permission varchar(50)      not null,
    constraint pk_user_permissions primary key (user_id, permission)
);

--rollback drop table auth.user_permissions;
