# The workspace's checkouts, and whether a module's Debug build is older than its checkout. Sourced by workspace.sh
# and playground.sh; not run on its own.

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

# The Debug output folder the playground loads the module's server part from (AppHost.cs).
module_bin() { # <checkout> <folder, e.g. Module.Seo>
  local name="${2#Module.}"
  echo "$1/src/WebApi.Modules.$name.Web/bin/Debug"
}

# Written next to that output after each build by these scripts: the HEAD it was built from. Its time is the build's.
module_stamp() { echo "$(module_bin "$1" "$2")/.playground-build"; }

# Builds a module checkout (Debug, as the playground loads it) and stamps the build.
build_module() { # <checkout> <folder>
  (cd "$1" && dotnet build -c Debug -nologo -v:q -clp:ErrorsOnly) || return 1
  git -C "$1" rev-parse HEAD >"$(module_stamp "$1" "$2")"
}

# Prints why the module's build is out of date, or nothing when it is current:
#   - no build at all;
#   - HEAD moved since the last build by these scripts (a pull, a checkout of another branch);
#   - a source file (under src/, or a build file at the root) changed after the build, e.g. a local edit.
# A build made outside these scripts (Visual Studio, a plain dotnet build) has no stamp; then the server part's
# assembly stands in for the build's time and HEAD is not compared.
module_staleness() { # <checkout> <folder>
  local root="$1" folder="$2" name="${2#Module.}" stamp ref head built newer
  stamp="$(module_stamp "$root" "$folder")"
  ref="$(module_bin "$root" "$folder")/net10.0/soft.square.net.WebApi.Modules.$name.Web.dll"
  if [[ ! -f "$ref" ]]; then echo "not built"; return; fi
  if [[ -f "$stamp" ]]; then
    ref="$stamp"
    head="$(git -C "$root" rev-parse HEAD 2>/dev/null || true)"
    built="$(head -n 1 "$stamp")"
    if [[ -n "$head" && "$head" != "$built" ]]; then
      echo "HEAD is ${head:0:9}, built from ${built:0:9}"; return
    fi
  fi
  newer="$(find "$root/src" \( -name bin -o -name obj -o -name node_modules \) -prune -o -type f -newer "$ref" \
             \( -name '*.cs' -o -name '*.razor' -o -name '*.cshtml' -o -name '*.csproj' -o -name '*.props' \
                -o -name '*.targets' -o -name '*.json' -o -name '*.resx' -o -name '*.css' -o -name '*.js' \) -print -quit)"
  [[ -z "$newer" ]] && newer="$(find "$root" -maxdepth 1 -type f -newer "$ref" \
             \( -name '*.props' -o -name '*.targets' -o -name 'global.json' -o -name 'NuGet.Config' \) -print -quit)"
  if [[ -n "$newer" ]]; then echo "${newer#"$root"/} changed after the build"; fi
}
