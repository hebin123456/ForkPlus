#!/usr/bin/env bash
# Run from the repository root after building ForkPlus.sln.
set -euo pipefail
export LC_ALL=C
config=${1:-Debug}
work=$(mktemp -d)
trap 'rm -rf -- "$work"' EXIT

# Discover test assemblies from the same solution and configuration as dotnet test.
dotnet sln ForkPlus.sln list > "$work/projects"
assemblies=()
while IFS= read -r project; do
  [[ $project == *.csproj ]] || continue
  properties=$(dotnet msbuild "$project" -nologo -property:Configuration="$config" -getProperty:IsTestProject,TargetPath)
  is_test=$(jq -er '.Properties.IsTestProject | ascii_downcase' <<<"$properties")
  if [[ $is_test == true ]]; then
    dll=$(jq -er '.Properties.TargetPath' <<<"$properties")
    [[ -f $dll ]] || { echo "::error::Missing test assembly $dll"; exit 1; }
    assemblies+=("$dll")
  fi
done < "$work/projects"
(( ${#assemblies[@]} )) || { echo "::error::No test assemblies discovered"; exit 1; }

# VSTest writes the identities used by FullyQualifiedName filters directly to a file.
# Its human-readable console output includes theory parameters, truncation and warnings.
discover() {
  local name=$1
  shift
  if ! dotnet vstest "${assemblies[@]}" --ListFullyQualifiedTests \
      --ListTestsTargetPath:"$work/$name.raw" "$@" > "$work/$name.log" 2>&1; then
    cat "$work/$name.log"
    exit 1
  fi
  sort -u "$work/$name.raw" > "$work/$name"
  if [[ ! -s $work/$name ]]; then
    cat "$work/$name.log"
    echo "::error::No tests discovered for $name"
    exit 1
  fi
  echo "$name: $(wc -l < "$work/$name") unique test methods"
}

discover all
# The matrix is the single source of truth. Manual screenshots are opt-in but
# must also be accounted for, and must not run in any regular shard.
mapfile -t filters < <(grep -oP '^\s+test-filter:\s*"\K[^"]+' .github/workflows/build.yml)
(( ${#filters[@]} )) || { echo "::error::No matrix filters found"; exit 1; }
filters+=('FullyQualifiedName~ForkPlus.Tests.Manual')
for index in "${!filters[@]}"; do
  name=shard-$((index + 1))
  echo "$name filter: ${filters[$index]}"
  discover "$name" "--TestCaseFilter:${filters[$index]}"
  cat "$work/$name" >> "$work/combined"
done

sort "$work/combined" > "$work/sorted"
uniq "$work/sorted" > "$work/union"
uniq -d "$work/sorted" > "$work/overlap"
comm -23 "$work/all" "$work/union" > "$work/missing"
comm -13 "$work/all" "$work/union" > "$work/extra"
failed=0
for problem in overlap missing extra; do
  if [[ -s $work/$problem ]]; then
    echo "::error::Test partition $problem ($(wc -l < "$work/$problem") methods)"
    head -30 "$work/$problem"
    failed=1
  fi
done
exit "$failed"
