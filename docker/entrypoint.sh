#!/usr/bin/env bash
set -euo pipefail

export ASPNETCORE_URLS="http://0.0.0.0:${PORT:-8080}"

dotnet /app/api/EventHorizon.Api.dll &
API_PID=$!

# Give the API a brief moment to complete startup EF Core migrations before the worker starts polling
sleep 3

dotnet /app/worker/EventHorizon.Worker.dll &
WORKER_PID=$!

cleanup() {
  kill -TERM "$API_PID" "$WORKER_PID" 2>/dev/null || true
}
trap cleanup SIGTERM SIGINT

wait -n "$API_PID" "$WORKER_PID"
EXIT_CODE=$?
cleanup
wait || true
exit "$EXIT_CODE"
