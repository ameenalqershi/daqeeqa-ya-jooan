#!/usr/bin/env bash
set -euo pipefail
# Destructive cleanup is restricted to the disposable GitHub-hosted CI project.
[[ "${GITHUB_ACTIONS:-}" == true && "${COMPOSE_PROJECT_NAME:-}" == daqeeqa-ci ]]
compose=(docker compose --env-file .env -f infra/compose.yaml)
cleanup() { "${compose[@]}" down -v --remove-orphans; }
trap cleanup EXIT
"${compose[@]}" config --quiet
"${compose[@]}" up --build -d
url="http://127.0.0.1:5080"
wait_status() {
  local endpoint="$1" expected="$2" actual
  for _ in $(seq 1 60); do
    actual=$(curl -s --max-time 12 -o /dev/null -w '%{http_code}' "$url/$endpoint" || true)
    if [[ "$actual" == "$expected" ]]; then return 0; fi
    sleep 2
  done
  echo "Unexpected HTTP status for $endpoint (expected $expected)" >&2
  return 1
}
wait_status health/live 200
wait_status health/ready 200
"${compose[@]}" exec -T api id -u | grep -Ev '^0$'
"${compose[@]}" exec -T db sh -ec 'psql -v ON_ERROR_STOP=1 -U "$POSTGRES_USER" -d "$POSTGRES_DB"' < infra/relational-smoke.sql
"${compose[@]}" exec -T db sh -ec 'psql -v ON_ERROR_STOP=1 -U "$POSTGRES_USER" -d "$POSTGRES_DB"' < infra/concurrency-smoke.sql
bash infra/upgrade-smoke.sh
"${compose[@]}" exec -T db sh -ec 'psql -v ON_ERROR_STOP=1 -U "$POSTGRES_USER" -d "$POSTGRES_DB" -c "CREATE TABLE restore_probe (id integer PRIMARY KEY); INSERT INTO restore_probe VALUES (42);"'
"${compose[@]}" exec -T db sh -ec 'pg_dump -Fc -U "$POSTGRES_USER" "$POSTGRES_DB"' > "$RUNNER_TEMP/daqeeqa.dump"
"${compose[@]}" exec -T db sh -ec 'createdb -U "$POSTGRES_USER" daqeeqa_restore_probe'
"${compose[@]}" exec -T db sh -ec 'pg_restore --exit-on-error -U "$POSTGRES_USER" -d daqeeqa_restore_probe' < "$RUNNER_TEMP/daqeeqa.dump"
"${compose[@]}" exec -T db sh -ec 'psql -At -U "$POSTGRES_USER" -d daqeeqa_restore_probe -c "SELECT id FROM restore_probe"' | grep -Fx 42
"${compose[@]}" exec -T db sh -ec 'psql -At -U "$POSTGRES_USER" -d daqeeqa_restore_probe -c "SELECT count(*) FROM \"__EFMigrationsHistory\""' | grep -Fx 11
"${compose[@]}" stop db
wait_status health/live 200
wait_status health/ready 503
"${compose[@]}" start db
wait_status health/ready 200
echo 'Compose, migration, readiness failure/recovery and backup/restore passed.'
