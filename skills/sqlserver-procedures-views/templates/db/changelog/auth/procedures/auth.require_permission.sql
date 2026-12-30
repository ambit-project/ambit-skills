--liquibase formatted sql

--changeset shop:procedure-auth-require-permission runOnChange:true splitStatements:false stripComments:false
--comment: The first step of every procedure that changes something. Gives back the person.
create or alter procedure auth.require_permission
    @permission varchar(50),
    @actor_id uniqueidentifier output
as
begin
    set nocount, xact_abort on;

    set @actor_id = try_convert(uniqueidentifier, session_context(N'actor_id'));
    if @actor_id is null
        throw 50001, N'No actor in this session.', 1;
    if not exists (select 1 from auth.user_permissions as p where p.user_id = @actor_id and p.permission = @permission)
        throw 51300, N'You are not allowed to do this.', 1;
end;
