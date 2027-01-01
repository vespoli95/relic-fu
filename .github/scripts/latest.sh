#!/usr/bin/env bash
# Prints latest.json, which tells the game about a release. GameRelease in Updates.cs reads it.
# latest.sh <version the game calls itself> <release tag> <zip>
set -euo pipefail
version="$1" tag="$2" zip="$3"
# The game refuses anything else, and then nobody would get this update.
for name in "$version" "$tag" "$(basename "$zip")"; do
  if ! printf '%s' "$name" | grep -qE '^[A-Za-z0-9][A-Za-z0-9._-]{0,99}$'; then echo "::error::'$name' can't be used in a release." >&2; exit 1; fi
done
printf '{"version":"%s","tag":"%s","file":"%s","bytes":%s,"sha256":"%s"}\n' \
  "$version" "$tag" "$(basename "$zip")" "$(stat -c %s "$zip")" "$(sha256sum "$zip" | cut -d ' ' -f 1)"
