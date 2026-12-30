#!/usr/bin/env bash
# The PostgreSQL skill is made in Ambit Studio. This copies it from a commit, or checks that the copy is the same.
#   scripts/copy-postgres.sh <commit> [repository]
#   scripts/copy-postgres.sh --check [repository]
set -euo pipefail
cd "$(dirname "$0")/.."

path=skills/postgres-procedures-views
repository="${2:-https://github.com/ambit-project/ambit.studio.app}"
commit="${1:?Give a commit, or --check}"
[ "$commit" = --check ] && commit=$(sed -n 's/^commit: //p' "$path/SOURCE")

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
git clone --quiet --no-checkout "$repository" "$work/studio"
commit=$(git -C "$work/studio" rev-parse "$commit^{commit}")
mkdir "$work/new"
git -C "$work/studio" archive "$commit" ".claude/$path" | tar -x -C "$work/new" --strip-components=3
printf 'Made in https://github.com/ambit-project/ambit.studio.app, change it there.\ncommit: %s\n' "$commit" > "$work/new/SOURCE"

if [ "$1" = --check ]; then
    diff -r "$work/new" "$path" && echo "The copy is the same as in $commit."
else
    rm -rf "$path"
    cp -r "$work/new" "$path"
    echo "Copied from $commit."
fi
