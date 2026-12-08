#!/usr/bin/env bash
# Clones and builds the workspace the SeoFlow playground loads (samples/SeoFlow/README.md, "The workspace"):
# the platform and every module of the flow, at their default branches, next to each other in one folder.
#
#   e2e/scripts/workspace.sh <workspace>           clone what is missing, then build every checkout (Debug)
#   e2e/scripts/workspace.sh <workspace> --no-build
#
# Each module builds against the platform packages, so GITHUB_PACKAGES_TOKEN must be set (README.md, "Building").
# A checkout that is already there is built as it is: point one at a fix branch by checking it out yourself.
set -euo pipefail

ws="${1:?usage: workspace.sh <workspace> [--no-build]}"
build=1
[[ "${2:-}" == "--no-build" ]] && build=0
mkdir -p "$ws"
source "$(dirname "$0")/modules.sh"

for entry in "${repos[@]}"; do
  read -r folder repo branch <<<"$entry"
  if [[ ! -d "$ws/$folder" ]]; then
    git clone --quiet --depth 1 --branch "$branch" "https://github.com/soft-square-net/$repo.git" "$ws/$folder"
  fi
  echo "$folder: $(git -C "$ws/$folder" log -1 --format='%h %s')"
done

[[ $build == 1 ]] || exit 0

# The platform is built by the playground itself (it references the platform's projects); the modules are loaded from
# their own Debug build output.
for entry in "${repos[@]}"; do
  read -r folder _ _ <<<"$entry"
  [[ "$folder" == Platform ]] && continue
  echo "::group::build $folder"
  build_module "$ws/$folder" "$folder"
  echo "::endgroup::"
done
