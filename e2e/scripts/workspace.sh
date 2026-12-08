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

# Folder, repository and branch. Keep in step with the modules in samples/SeoFlow/playground/AppHost.cs.
repos=(
  "Platform ModularBlazor.Platform main"
  "Module.DynamicFields ModularBlazor.Module.DynamicFields master"
  "Module.Storage ModularBlazor.Module.Storage main"
  "Module.Content ModularBlazor.Module.Content main"
  "Module.ContentDesigner ModularBlazor.Module.ContentDesigner main"
  "Module.Keywords ModularBlazor.Module.Keywords master"
  "Module.Taxonomies ModularBlazor.Module.Taxonomies master"
  "Module.Seo ModularBlazor.Module.Seo main"
  "Module.Ai ModularBlazor.Module.Ai main"
  "Module.Impersonation ModularBlazor.Module.Impersonation main"
  "Module.Site ModularBlazor.Module.Site main"
)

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
  (cd "$ws/$folder" && dotnet build -c Debug -nologo -v:q -clp:ErrorsOnly)
  echo "::endgroup::"
done
