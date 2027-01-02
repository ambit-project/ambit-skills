--liquibase formatted sql

--changeset studio:20270102-01-add-names splitStatements:false stripComments:false
--comment: Names of people as they were at the time of the change. Otherwise a new surname would also change the old entries.
set local role app_owner;

alter table audit.change_log
    add column names jsonb;
comment on column audit.change_log.names is
    'The person who made the change and the people among the values, by their id. Null in entries from before this column.';

reset role;

--rollback alter table audit.change_log drop column names;
