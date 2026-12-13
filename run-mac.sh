#!/bin/bash
# Runs Dawra on a Mac (or Linux): SQL Server 2022 in Docker + the ASP.NET Core site on .NET 10.
#   ./run-mac.sh           start (creates and seeds the database on first run)
#   ./run-mac.sh --reset   drop and rebuild the database
# The SQL Server sa password comes from DAWRA_SA_PASSWORD, or is generated once and kept in .sa-password (git-ignored).
set -e
cd "$(dirname "$0")"

command -v docker >/dev/null || { echo "Docker Desktop is needed: https://www.docker.com/products/docker-desktop/"; exit 1; }
docker info >/dev/null 2>&1 || { echo "Docker is installed but not running. Start it, then run this again."; exit 1; }
command -v dotnet >/dev/null || { echo ".NET 10 SDK is needed: https://dotnet.microsoft.com/download/dotnet/10.0"; exit 1; }

DB=DawraMarketplace
PORT=14333
NAME=dawra-sql
if [ -n "$DAWRA_SA_PASSWORD" ]; then PW="$DAWRA_SA_PASSWORD"
elif [ -f .sa-password ]; then PW="$(cat .sa-password)"
else PW="Dawra_$(openssl rand -hex 8)!A1"; echo "$PW" > .sa-password; chmod 600 .sa-password; fi
SQLCMD=(docker exec -i "$NAME" /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$PW" -C -b)

if ! docker ps -a --format '{{.Names}}' | grep -qx "$NAME"; then
  echo "Creating the SQL Server container (first run downloads about 1.5 GB)..."
  docker run -d --name "$NAME" --platform linux/amd64 -e ACCEPT_EULA=Y -e MSSQL_SA_PASSWORD="$PW" -p "$PORT:1433" \
    mcr.microsoft.com/mssql/server:2022-latest >/dev/null
fi
docker start "$NAME" >/dev/null

echo -n "Waiting for SQL Server"
for i in $(seq 1 60); do
  if "${SQLCMD[@]}" -Q "SELECT 1" >/dev/null 2>&1; then break; fi
  echo -n "."; sleep 2
  [ "$i" = 60 ] && { echo; echo "SQL Server did not start. Check Docker."; exit 1; }
done
echo " ready."

if [ "$1" = "--reset" ]; then
  "${SQLCMD[@]}" -Q "IF DB_ID('$DB') IS NOT NULL BEGIN ALTER DATABASE $DB SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE $DB; END" >/dev/null
fi
if [ -z "$("${SQLCMD[@]}" -h -1 -Q "SET NOCOUNT ON; SELECT name FROM sys.databases WHERE name='$DB'" | tr -d '[:space:]')" ]; then
  echo "Creating the database (schema, seed data, web helpers)..."
  for f in database/01_schema.sql database/02_seed_data.sql database/03_web_helpers.sql; do
    "${SQLCMD[@]}" < "$f" >/dev/null
  done
  echo "Database ready. Admin login: mona.hassan / Pass@001"
fi

export ConnectionStrings__Marketplace="Server=localhost,$PORT;Database=$DB;User Id=sa;Password=$PW;TrustServerCertificate=True"
(for i in $(seq 1 120); do curl -s -o /dev/null http://localhost:5089 && { command -v open >/dev/null && open "http://localhost:5089"; exit; }; sleep 1; done) &
echo "Starting the website at http://localhost:5089 (Ctrl+C to stop)..."
dotnet run --project Marketplace.csproj --urls http://localhost:5089
