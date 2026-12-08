#!/usr/bin/env bash
# Starts the SeoFlow playground for the smoke suite, in the background, and waits until every part answers.
#
#   e2e/scripts/playground.sh <workspace> [log file]
#
# It uses its own data volume (seoflow-e2e), so the playground's usual data (seoflow-playground-data) stays as it is.
# Stop it with: kill $(cat e2e/.state/playground.pid)  (Aspire then stops its containers).
set -euo pipefail

ws="$(cd "${1:?usage: playground.sh <workspace> [log]}" && pwd)"
here="$(cd "$(dirname "$0")/.." && pwd)"
log="${2:-$here/.state/playground.log}"
mkdir -p "$here/.state" "$(dirname "$log")"

dotnet run --project "$here/../samples/SeoFlow/playground" --launch-profile dev -p:Workspace="$ws/" \
  -- --Playground:Volume=seoflow-e2e >"$log" 2>&1 &
echo $! >"$here/.state/playground.pid"

# The first start builds the platform and pulls PostgreSQL: allow 20 minutes.
deadline=$((SECONDS + 1200))
for url in http://localhost:5090/health http://localhost:5080/health http://localhost:5070/ http://acme.localhost:5085/robots.txt; do
  host_header=()
  # curl resolves *.localhost itself on most systems; ask the gateway on 127.0.0.1 with the site's Host to be sure.
  if [[ "$url" == http://acme.localhost:* ]]; then host_header=(-H "Host: acme.localhost:5085"); url="http://127.0.0.1:5085/robots.txt"; fi
  until curl -sf -o /dev/null "${host_header[@]}" "$url"; do
    if ! kill -0 "$(cat "$here/.state/playground.pid")" 2>/dev/null; then
      echo "The playground stopped. Its log:"; tail -n 80 "$log"; exit 1
    fi
    if (( SECONDS > deadline )); then
      echo "The playground did not answer at $url in time. Its log:"; tail -n 80 "$log"; exit 1
    fi
    sleep 5
  done
  echo "up: $url"
done
