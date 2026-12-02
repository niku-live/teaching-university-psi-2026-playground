#!/usr/bin/env bash
# Builds the image, starts it and checks that it really starts up and serves requests.
# Works on Linux, macOS and Git Bash on Windows. Used by CI (.github/workflows/container.yml);
# run it locally with: bash smoke-test.sh
set -euo pipefail
cd "$(dirname "$0")"

# Its own Compose project and port: `docker compose down -v` at the end then removes only
# this test's container and volume, never the app (and data) you started yourself with
# `docker compose up` on port 8080
export COMPOSE_PROJECT_NAME="studyspot-smoke-$$"
port="${API_PORT:-8099}"
export API_PORT="$port"

cleanup() {
    # Show what the API logged when something went wrong, then remove everything
    if [ "$1" != 0 ]; then docker compose logs api; fi
    docker compose down -v
}
trap 'cleanup $?' EXIT

docker compose up --build --detach

# Running is not the same as ready: wait for the readiness check (Part 2). --max-time on
# every request: a server that accepts the connection but never answers must not hang the script.
for attempt in $(seq 1 30); do
    if curl --fail --silent --max-time 5 "http://localhost:$port/health/ready" > /dev/null; then
        break
    fi
    if [ "$attempt" = 30 ]; then
        echo "The API did not become ready in 30 seconds" >&2
        exit 1
    fi
    sleep 1
done

# One real request that goes through the database, and the React page
curl --fail --silent --show-error --max-time 10 "http://localhost:$port/api/studysessions"
echo
curl --fail --silent --show-error --max-time 10 "http://localhost:$port/" | grep --quiet '<div id="root">'
echo "Smoke test passed"
