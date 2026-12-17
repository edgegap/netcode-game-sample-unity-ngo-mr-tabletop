#!/usr/bin/env bash
# Runs scripts/edgegap-setup.mjs (Node.js 22). Needs EDGEGAP_API_TOKEN in the environment.
exec node "$(dirname "$0")/edgegap-setup.mjs" "$@"
