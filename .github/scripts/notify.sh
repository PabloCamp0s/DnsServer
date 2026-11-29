#!/usr/bin/env bash
# Opens an issue in this repo unless an open issue with the same title already exists
# (the workflow runs daily; this avoids repeating the same notification).
set -euo pipefail
title="$1"; body="$2"
existing=$(gh issue list -R "$GITHUB_REPOSITORY" --state open --limit 100 --json number,title \
  | jq -r --arg t "$title" '.[] | select(.title == $t) | .number' | head -n1)
if [ -n "$existing" ]; then
  echo "Ya existe la issue #$existing: \"$title\""
else
  gh issue create -R "$GITHUB_REPOSITORY" --title "$title" --body "$body"
fi
