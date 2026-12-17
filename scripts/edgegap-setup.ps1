# Runs scripts/edgegap-setup.mjs (Node.js 22). Needs $env:EDGEGAP_API_TOKEN to be set.
node (Join-Path $PSScriptRoot 'edgegap-setup.mjs') @args
exit $LASTEXITCODE
