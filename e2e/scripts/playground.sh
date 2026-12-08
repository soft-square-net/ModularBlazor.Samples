#!/usr/bin/env bash
# Starts the SeoFlow playground for the smoke suite, in the background, and waits until every part answers.
#
#   e2e/scripts/playground.sh <workspace> [log file] [--no-rebuild]
#
# The playground loads each module's existing Debug build, so a module pulled (or edited) since its last build would
# run its old code. Before starting, this script rebuilds every module whose build is out of date: HEAD moved since the
# build, or a source file is newer than it (e2e/scripts/modules.sh). An up-to-date module is not touched. With
# --no-rebuild it only names the out-of-date modules and starts anyway (to test an old build on purpose).
# The platform needs nothing: the playground builds it from source on every start.
#
# It uses its own data volume (seoflow-e2e), so the playground's usual data (seoflow-playground-data) stays as it is.
# Stop it with: kill $(cat e2e/.state/playground.pid)  (Aspire then stops its containers).
set -euo pipefail

rebuild=1
args=()
for arg in "$@"; do
  case "$arg" in
    --no-rebuild) rebuild=0 ;;
    *) args+=("$arg") ;;
  esac
done
ws="$(cd "${args[0]:?usage: playground.sh <workspace> [log] [--no-rebuild]}" && pwd)"
here="$(cd "$(dirname "$0")/.." && pwd)"
log="${args[1]:-$here/.state/playground.log}"
mkdir -p "$here/.state" "$(dirname "$log")"
source "$here/scripts/modules.sh"

# Another playground on the fixed ports would answer the checks below in this one's place (and lock the module builds).
if curl -sf -o /dev/null --max-time 3 http://localhost:5090/health; then
  echo "Something already answers on http://localhost:5090 (another playground?). Stop it first; this one uses the same ports."
  exit 1
fi

stale=()
for entry in "${repos[@]}"; do
  read -r folder _ _ <<<"$entry"
  [[ "$folder" == Platform ]] && continue
  [[ -d "$ws/$folder" ]] || continue # the playground itself names a missing checkout
  why="$(module_staleness "$ws/$folder" "$folder")"
  if [[ -n "$why" ]]; then stale+=("$folder"); echo "$folder: out of date ($why)"; fi
done
if (( ${#stale[@]} > 0 )); then
  if (( rebuild )); then
    for folder in "${stale[@]}"; do
      echo "build $folder"
      build_module "$ws/$folder" "$folder" || { echo "$folder did not build; the playground was not started."; exit 1; }
    done
  else
    echo "WARNING: --no-rebuild: the playground loads the old builds of ${stale[*]}."
  fi
fi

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
