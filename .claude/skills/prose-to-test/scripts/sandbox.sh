#!/usr/bin/env bash
# Copies the working tree (tracked and new files, uncommitted edits included) into a
# throwaway directory, so prototype tests and planted violations never touch the repo.
# Re-running replaces the copy.
#   sandbox.sh <dest>    dest must be outside the repository
set -euo pipefail
repo="$(git rev-parse --show-toplevel)"
dest="$(realpath -m "${1:?usage: sandbox.sh <dest>}")"
case "$dest/" in "$repo/"*) echo "dest must be outside the repository" >&2; exit 2 ;; esac
case "$repo/" in "$dest/"*) echo "dest must not contain the repository" >&2; exit 2 ;; esac
if [ -e "$dest" ] && [ ! -e "$dest/.prose-sandbox" ]; then
  echo "$dest exists and is not a sandbox; choose another path" >&2; exit 2
fi
rm -rf "$dest"
mkdir -p "$dest"
touch "$dest/.prose-sandbox"
cd "$repo"
git ls-files -z --cached --others --exclude-standard -- . ':!graphify-out' \
  | rsync -a --from0 --files-from=- --ignore-missing-args ./ "$dest/"
echo "$dest"
