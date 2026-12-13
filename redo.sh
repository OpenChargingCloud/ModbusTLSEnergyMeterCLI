#!/bin/sh
#
# Re-register the submodules declared in .gitmodules.
#

set -eu

git config -f .gitmodules --get-regexp '^submodule\..*\.path$' |
    while IFS=' ' read -r path_key path
    do
        url_key=$(printf '%s\n' "$path_key" | sed 's/\.path$/.url/')
        url=$(git config -f .gitmodules --get "$url_key")
        git submodule add "$url" "$path"
    done
