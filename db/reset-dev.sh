#!/usr/bin/env bash
# DEVELOPMENT ONLY. Wipes the local Docker database and applies every migration in
# db/migrations in name order (V001, V002, ...). Never run this against the server.
#
# Usage (from the repo root, with `docker compose up -d` already running):
#   ./db/reset-dev.sh
set -euo pipefail

CONTAINER=oficialia-db
DB=oficialia
USER=oficialia
MIGRATIONS_DIR="$(cd "$(dirname "$0")/migrations" && pwd)"

# psql inside the container; ON_ERROR_STOP makes it abort on the first SQL error.
run_psql() {
    docker exec -i "$CONTAINER" psql -q -v ON_ERROR_STOP=1 -U "$USER" -d "$DB" "$@"
}

echo "Resetting schema 'public' in $DB..."
run_psql -c "DROP SCHEMA public CASCADE; CREATE SCHEMA public;"

for file in "$MIGRATIONS_DIR"/V*.sql; do
    echo "Applying $(basename "$file")"
    run_psql < "$file"
done

echo "Done."
