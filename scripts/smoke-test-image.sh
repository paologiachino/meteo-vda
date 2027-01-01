#!/bin/sh
# Deploys the production image as a release would and checks it:
#   1. without settings it stops and names the missing one
#   2. the migrate step, twice, with the migrator role
#   3. the service with the app role, which reads no source: health, the website, non-root user, role in use
#
# Usage: scripts/smoke-test-image.sh <image> <docker network> <db container>
# Environment: SMOKE_DB_HOST (as seen from the network), METEO_VDA_MIGRATOR_PASSWORD,
# METEO_VDA_APP_PASSWORD. The database is the one of docker/dev/postgres-init.
set -eu
IMAGE=$1 NETWORK=$2 DB_CONTAINER=$3
DB="Host=$SMOKE_DB_HOST;Database=meteo_vda_dev"
MIGRATION="$DB;Username=meteo_vda_dev_migrator;Password=$METEO_VDA_MIGRATOR_PASSWORD"
APP="$DB;Username=meteo_vda_dev_app;Password=$METEO_VDA_APP_PASSWORD;Application Name=smoke"
RUN=meteo-vda-smoke-$$
URL=http://127.0.0.1:18090
status=0
pass() { echo "PASS  $1"; }
fail() { echo "FAIL  $1"; status=1; }
check() { if [ "$2" = "$3" ]; then pass "$1"; else fail "$1 (expected $2, got $3)"; fi; }

cleanup() {
  [ $status = 0 ] || docker logs "$RUN" 2>&1 | tail -40 || true
  docker rm -f "$RUN" >/dev/null 2>&1 || true
}
trap cleanup EXIT

# 1. Without settings
check "missing setting is named" "METEO_VDA_DB_CONNECTION is not set." "$(docker run --rm "$IMAGE" || true)"

# 2. Migrate step: the second time there is nothing to do
migrate() { docker run --rm --network "$NETWORK" -e "METEO_VDA_DB_MIGRATION_CONNECTION=$MIGRATION" "$IMAGE" migrate; }
if migrate; then pass "migrate step"; else fail "migrate step"; exit 1; fi
check "second migrate step" "Migrations applied: 0." "$(migrate 2>&1)"

# 3. The service with the app role
docker run -d --name "$RUN" --network "$NETWORK" -p 127.0.0.1:18090:8080 \
  -e "METEO_VDA_DB_CONNECTION=$APP" "$IMAGE" >/dev/null
i=0
until [ "$(curl -s -o /dev/null -w '%{http_code}' -m 10 "$URL/api/v1/health")" = 200 ]; do
  i=$((i + 1)); [ $i -gt 30 ] && { fail "the service did not become ready"; exit 1; }
  sleep 1
done
check "health" '{"status":"ok","last_read_at":null}' "$(curl -s -m 10 "$URL/api/v1/health")"
for path in stations collection events/thresholds openapi.json; do
  check "$path" 200 "$(curl -s -o /dev/null -w '%{http_code}' -m 10 "$URL/api/v1/$path")"
done
for path in "" neve eventi soglie; do
  check "page /$path" "<title>Meteo VdA</title>" "$(curl -s -m 10 "$URL/$path" | grep -o '<title>.*</title>')"
done
check "unknown address of the API" 404 "$(curl -s -o /dev/null -w '%{http_code}' -m 10 "$URL/api/nothing")"
check "conditions" 200 "$(curl -s -o /dev/null -w '%{http_code}' -m 10 -H 'Content-Type: application/json' \
  -d '{"points":[{"lat":45.7,"lon":6.9}]}' "$URL/api/v1/conditions")"
# The answer needs the time zone of the place, which the image must know
EVENTS="$URL/api/v1/events?from=2026-01-01T00:00:00Z&to=2026-02-01T00:00:00Z"
check "events" 200 "$(curl -s -o /dev/null -w '%{http_code}' -m 10 "$EVENTS")"
i=0
until curl -s -m 10 "$EVENTS" | grep -q '"calculated_at":"'; do
  i=$((i + 1)); [ $i -gt 30 ] && break
  sleep 1
done
if [ $i -le 30 ]; then pass "events calculated at the start"; else fail "events calculated at the start"; fi
if [ "$(docker exec "$RUN" id -u)" != 0 ]; then pass "runs as non-root"; else fail "runs as root"; fi
check "database role in use" meteo_vda_dev_app "$(docker exec "$DB_CONTAINER" psql -U postgres -At -c \
  "SELECT string_agg(DISTINCT usename, ',') FROM pg_stat_activity WHERE application_name = 'smoke'")"

exit $status
