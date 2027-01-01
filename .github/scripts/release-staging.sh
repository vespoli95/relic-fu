#!/usr/bin/env bash
# Publishes a tested staging build, then tells players' games about it. Used by staging-track.yml.
# Does nothing when players already have this commit.
# release-staging.sh <folder with the game>, with VERSION, GH_TOKEN and GH_REPO set.
#
# To take a bad release back, put an older one's latest.json on the "staging" release:
#   gh release download staging-v<older version> -p latest.json && gh release upload staging latest.json --clobber
# Games then go back to it, because any version other than the newest counts as old.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
tag="staging-v${VERSION:?}"
zip="$PWD/RelicRumble-Windows-x64.zip"

for file in RelicRumble.exe UnityPlayer.dll RelicRumble_Data/StreamingAssets/channel.txt; do
  if [ ! -e "$1/$file" ]; then echo "::error::The game has no $file."; exit 1; fi
done

current=""
if gh release download staging -p latest.json -O current.json 2> /dev/null; then current="$(sed -n 's/.*"version":"\([^"]*\)".*/\1/p' current.json)"; fi
if [ -n "$current" ] && [ "$(gh api "repos/$GH_REPO/commits/staging-v$current" --jq .sha 2> /dev/null)" = "$GITHUB_SHA" ]; then
  # The weekly run often finds nothing new, and every release is a large download for every player.
  echo "::notice title=Nothing new to release::Players already have this commit, as $current."
  exit 0
fi

(cd "$1" && zip -qr "$zip" .)
bash "$here/latest.sh" "$VERSION" "$tag" "$zip" > latest.json
cat latest.json

run="$GITHUB_SERVER_URL/$GITHUB_REPOSITORY/actions/runs/$GITHUB_RUN_ID"
if gh release view "$tag" > /dev/null 2>&1; then
  gh release upload "$tag" "$zip" latest.json --clobber # An earlier try stopped halfway.
else
  gh release create "$tag" "$zip" latest.json --prerelease --latest=false --target "$GITHUB_SHA" \
    --title "Relic Rumble $VERSION (staging)" --notes "Unpack it into a folder of its own and start RelicRumble.exe. It updates itself from then on. Checks: $run"
fi

# From here on, players get it. The file comes last, so that no game hears of a release it can't download yet.
if ! gh release view staging > /dev/null 2>&1; then
  gh release create staging --prerelease --latest=false --target "$GITHUB_SHA" --title "Newest staging version" \
    --notes "Players' games read latest.json here to find the newest staging release. Don't delete it."
fi
if [ "$(printf '%s\n' "$current" "$VERSION" | sort -V | tail -n 1)" != "$VERSION" ]; then
  echo "::warning title=Not sent to players::A newer run already released $current."
  exit 0
fi
gh release upload staging latest.json --clobber
echo "Released **$VERSION** to players: $GITHUB_SERVER_URL/$GITHUB_REPOSITORY/releases/tag/$tag" >> "$GITHUB_STEP_SUMMARY"
