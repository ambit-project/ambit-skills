-- Run once by an administrator, with sqlcmd: the database, the login of the service and its user.
-- Expects the variable API_PASSWORD. Safe to run again.
if db_id(N'shop') is null
    create database shop;
go
-- Who reads does not wait for who writes, as in PostgreSQL.
if (select is_read_committed_snapshot_on from sys.databases where name = N'shop') = 0
    alter database shop set read_committed_snapshot on with rollback immediate;
go
if suser_id(N'shop_api') is null
    create login shop_api with password = N'$(API_PASSWORD)', default_database = shop;
go
use shop;
go
-- No roles here. What the service may do is in the changelog.
if user_id(N'shop_api') is null
    create user shop_api for login shop_api;
go
