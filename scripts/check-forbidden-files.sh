#!/usr/bin/env bash
# Fails if an ignored file or an environment file is tracked by git, even one force-added past an ignore rule.
# Runs in pre-commit (git ls-files includes staged files) and in CI.
set -euo pipefail

# 1. any tracked file that an ignore rule covers
# 2. private notes, env files and keys by name, in case the ignore rules themselves are edited (docs/ is public here: the pitch and design are judged)
bad="$( { git ls-files --cached --ignored --exclude-standard; git ls-files | grep -E "^docs/private/|\.env$|(^|/)\.env\.[^/]*$|\.pem$|\.key$"; } | grep -vE "(^|/)\.env\.example$" | sort -u || true)"

if [ -n "$bad" ]; then
  echo "These files must never be committed:"
  echo "$bad"
  echo "Remove them with: git rm --cached <file>"
  exit 1
fi
