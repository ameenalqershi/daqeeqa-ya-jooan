#!/usr/bin/env bash
set -euo pipefail
[[ "${GITHUB_ACTIONS:-}" == true && "${COMPOSE_PROJECT_NAME:-}" == daqeeqa-ci ]]
compose=(docker compose --env-file .env -f infra/compose.yaml)
# Separate disposable database; never downgrade the API database.
"${compose[@]}" exec -T db sh -ec 'createdb -U "$POSTGRES_USER" daqeeqa_upgrade_probe'
run_sql() {
  "${compose[@]}" exec -T db sh -ec 'psql -v ON_ERROR_STOP=1 -U "$POSTGRES_USER" -d daqeeqa_upgrade_probe'
}
run_sql < "$RUNNER_TEMP/daqeeqa-baseline.sql"
printf 'CREATE TABLE upgrade_probe (id integer PRIMARY KEY); INSERT INTO upgrade_probe VALUES (42);\n' | run_sql
run_sql < "$RUNNER_TEMP/daqeeqa-upgrade.sql"
"${compose[@]}" exec -T db sh -ec 'psql -At -U "$POSTGRES_USER" -d daqeeqa_upgrade_probe -c "SELECT id FROM upgrade_probe"' | grep -Fx 42
"${compose[@]}" exec -T db sh -ec 'psql -At -U "$POSTGRES_USER" -d daqeeqa_upgrade_probe -c "SELECT count(*) FROM \"__EFMigrationsHistory\""' | grep -Fx 11
run_sql < infra/relational-smoke.sql
echo 'Upgrade from FoundationBaseline preserved existing data and passed relational checks.'
