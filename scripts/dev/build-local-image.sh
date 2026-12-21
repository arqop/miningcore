#!/usr/bin/env bash

set -euo pipefail

repository_root=$(git rev-parse --show-toplevel)
image=${IMAGE:-arqop/miningcore:vardiff-fractional-local}

if [[ -n "$(git -C "$repository_root" status --porcelain)" ]]; then
  echo "Local image build requires a clean committed checkout" >&2
  exit 1
fi

context_dir=$(mktemp -d)
trap 'rm -rf "$context_dir"' EXIT

git clone --local --no-hardlinks "$repository_root" "$context_dir/source"
git -C "$context_dir/source" switch -C main
docker build -t "$image" "$context_dir/source"
