#!/usr/bin/env bash
set -euo pipefail

if [ "$#" -ne 1 ] || [ -z "$1" ]; then
  echo "Usage: $0 <tag>" >&2
  exit 1
fi

TAG="$1"
REPO="DeMoZ/KruChaangPlatform"
SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/../.." && pwd)"
DEST_DIR="$REPO_ROOT/Assets/Project/Tests/Editor/LearningVectors"
FILES=(
  "vectors.schema.json"
  "mark-update.json"
  "log-append.json"
  "writer-merge.json"
  "guest-merge.json"
  "sentence-hidden-words.json"
  "sentence-check.json"
)

TMP_DIR="$(mktemp -d)"
trap 'rm -rf "$TMP_DIR"' EXIT

for FILE in "${FILES[@]}"; do
  echo "Fetching $FILE ($TAG)..."
  gh api "repos/$REPO/contents/vectors/$FILE?ref=$TAG" \
    -H "Accept: application/vnd.github.raw" > "$TMP_DIR/$FILE"
done

printf '%s\n' "$TAG" > "$TMP_DIR/VERSION"

mkdir -p "$DEST_DIR"
for FILE in "${FILES[@]}" "VERSION"; do
  mv -f "$TMP_DIR/$FILE" "$DEST_DIR/$FILE"
done

echo "Updated $DEST_DIR to $TAG"
