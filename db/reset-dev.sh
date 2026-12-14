#!/usr/bin/env bash
# DEVELOPMENT ONLY. Wipes the local Docker database and re-creates it by running the
# API's migration command (the same MigrationRunner the server uses on startup).
# Never run this against the server.
#
# Usage (from the repo root, with `docker compose up -d` already running):
#   ./db/reset-dev.sh
set -euo pipefail

CONTAINER=oficialia-db
DB=oficialia
USER=oficialia
REPO_ROOT="$(cd "$(dirname "$0")/.." && pwd)"

# dotnet may be installed per-user in ~/.dotnet (see README).
export PATH="$HOME/.dotnet:$PATH"

echo "Resetting schema 'public' in $DB..."
# PGOPTIONS hides the NOTICE lines DROP ... CASCADE prints for every table.
docker exec -i -e PGOPTIONS="-c client_min_messages=warning" "$CONTAINER" \
    psql -q -v ON_ERROR_STOP=1 -U "$USER" -d "$DB" \
    -c "DROP SCHEMA public CASCADE; CREATE SCHEMA public;" > /dev/null

echo "Applying migrations..."
# Uses appsettings.Development.json (connection to localhost:5435).
dotnet run --project "$REPO_ROOT/src/Oficialia.Api" -- migrate 2>&1 | grep -vE '^\s*$|info: Oficialia'

echo "Done."
