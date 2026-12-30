#!/usr/bin/env bash
# Installs the templates of the SQL Server skill in a new container, twice, and uses them. Needs only Docker.
#   scripts/test-sqlserver.sh [2022-latest]
set -euo pipefail
cd "$(dirname "$0")/../skills/sqlserver-procedures-views/templates"

image="mcr.microsoft.com/mssql/server:${1:-2022-latest}"
name="skill-sqlserver-$$"
password="Test-$RANDOM-$RANDOM-Aa1"
trap 'docker rm -f "$name" >/dev/null 2>&1; docker network rm "$name" >/dev/null 2>&1 || true' EXIT

docker build -q -t skill-sqlserver-liquibase db >/dev/null
docker network create "$name" >/dev/null
docker run -d --name "$name" --network "$name" --network-alias db -e ACCEPT_EULA=Y -e MSSQL_SA_PASSWORD="$password" "$image" >/dev/null

# The file, or the text, comes on the standard input. -b ends at the first error, -I is what procedures were made with.
sql() {
    local login=$1 database=$2
    docker exec -i -e SQLCMDPASSWORD="$password" -e API_PASSWORD="$password" "$name" \
        /opt/mssql-tools18/bin/sqlcmd -C -b -I -S localhost -U "$login" -d "$database" -i /dev/stdin
}
migrate() {
    docker run --rm --network "$name" skill-sqlserver-liquibase \
        --url="jdbc:sqlserver://db:1433;databaseName=shop;trustServerCertificate=true" \
        --username=sa --password="$password" --changelog-file=changelog.yaml "$@" 2>&1
}

for _ in $(seq 60); do
    if echo 'select 1' | sql sa master >/dev/null 2>&1; then break; fi
    sleep 1
done
sql sa master < setup.sql
sql sa master < setup.sql
migrate update | tail -n 5
migrate update | grep -E '^Run: +0$' || { echo "The second run has changed something."; exit 1; }

sql sa shop < tests/1-people.sql
sql shop_api shop < tests/2-orders.sql
sql sa shop < tests/3-history.sql

# Two people ship the same order. The second waits for the first and then has an old version.
order="exec sp_set_session_context N'actor_id', '00000000-0000-0000-0000-00000000000a';"
echo "$order exec shop_app.order_create N'Both', 1;" | sql shop_api shop
ship="$order declare @id uniqueidentifier, @v binary(8); select @id = id, @v = row_version from shop_app.orders where customer_name = N'Both';"
echo "$ship begin transaction; exec shop_app.order_ship @id, @v output; waitfor delay '00:00:03'; commit;" | sql shop_api shop &
first=$!
sleep 1
# With snapshots the second reads the version from before, without waiting.
second=$(echo "$ship exec shop_app.order_ship @id, @v output;" | sql shop_api shop || true)
wait "$first"
grep -q 'Msg 51901' <<<"$second" || { echo "Both have shipped it: $second"; exit 1; }
echo "two people: ok"

# The API, in the image of the SDK, so that .NET is not needed here.
connection="Server=db;Database=shop;Password=$password;TrustServerCertificate=true;User Id"
docker run --rm --network "$name" -v "$PWD/api:/source:ro" \
    -e ConnectionStrings__Shop="$connection=shop_api" -e ConnectionStrings__Admin="$connection=sa" \
    mcr.microsoft.com/dotnet/sdk:10.0 \
    sh -c 'cp -r /source /work && cd /work && rm -rf */bin */obj && dotnet run --project Shop.Api.Tests'

echo "All is well on $image"
