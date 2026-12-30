#!/usr/bin/env bash
set -euo pipefail

if [[ ${1:-} == --no-baseline ]]; then
  shift
fi

report=$(mktemp)
trap 'rm -f "$report"' EXIT

dotnet tool exec --yes --source https://api.nuget.org/v3/index.json \
  JetBrains.ReSharper.GlobalTools@2026.3.2.1 -- inspectcode "${1:-VoiceRinse.slnx}" \
  --no-build --no-updates --verbosity=ERROR --severity=WARNING --format=Sarif --output="$report"

jq -er '
  if (.runs | length == 0) or
    any(.runs[]; any(.invocations[]; .executionSuccessful != true) or (.results | type != "array"))
  then error("The ReSharper report is incomplete.")
  elif all(.runs[]; .results == []) then "ReSharper found no issues."
  else
    (.runs[].results[] |
      .locations[0].physicalLocation as $location |
      "\($location.artifactLocation.uri):\($location.region.startLine): \(.ruleId) \(.message.text)"),
    error("ReSharper found issues.")
  end
' "$report"
