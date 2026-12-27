$ErrorActionPreference = 'Stop'
$statePath = Join-Path $env:ProgramFiles 'RippleMic\installation.json'
if (-not (Test-Path -LiteralPath $statePath)) { exit 0 }
$device = (Get-Content -Raw -LiteralPath $statePath | ConvertFrom-Json).device
& (Join-Path $PSScriptRoot 'MicSetup.ps1') -Action Remove -Device $device
exit $LASTEXITCODE
