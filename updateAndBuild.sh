#!/bin/bash
#
# Pull the repository with its pinned submodules and build the solution.
#
# Pass --release to build the Release configuration.
# Pass --latest  to advance submodules to their remote tips before building
#                (leaves the working tree with updated gitlinks).
#

set -euo pipefail

cd "$(dirname "$0")"

configuration="Debug"
update_latest=0

for arg in "$@"; do
    case "$arg" in
        --release) configuration="Release" ;;
        --latest)  update_latest=1 ;;
        -h|--help)
            echo "Usage: $0 [--release] [--latest]"
            exit 0
            ;;
        *)
            echo "Unknown argument: $arg" >&2
            echo "Usage: $0 [--release] [--latest]" >&2
            exit 2
            ;;
    esac
done

git pull --ff-only
git submodule update --init --recursive

if [ "$update_latest" -eq 1 ]; then
    git submodule update --remote
fi

dotnet build ModbusTLSEnergyMeter.slnx --configuration "$configuration"
