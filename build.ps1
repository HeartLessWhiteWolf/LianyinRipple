$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
 & .\native\build.cmd
 if($LASTEXITCODE -ne 0){throw "C++ build or reader test failed."}
 if(Test-Path -LiteralPath .\dist\Ripple){Remove-Item -LiteralPath .\dist\Ripple -Recurse -Force}
 dotnet publish .\src\Ripple.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false -o .\dist\Ripple
 if($LASTEXITCODE -ne 0){throw 'Publish failed.'}
 Copy-Item -LiteralPath .\packaging\README-PORTABLE.md -Destination .\dist\Ripple\README.md
 Copy-Item -LiteralPath .\LICENSE -Destination .\dist\Ripple\LICENSE
 Get-ChildItem -LiteralPath .\dist\Ripple -File | Measure-Object -Property Length -Sum
} finally {Pop-Location}
