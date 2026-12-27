$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
 & .\native\build.cmd
 if($LASTEXITCODE -ne 0){throw "C++ build or reader test failed."}
 dotnet publish .\src\Ripple.csproj -c Release -o .\dist\Ripple -p:DebugType=None
 if($LASTEXITCODE -ne 0){throw 'Publish failed.'}
 Copy-Item -LiteralPath .\README.md -Destination .\dist\Ripple\README.md
 Get-ChildItem -LiteralPath .\dist\Ripple -File | Measure-Object -Property Length -Sum
} finally {Pop-Location}
