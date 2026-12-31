# Rebuild the current x64 portable distributions and the two Inno installers.
param([string]$Compiler = "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe")
$ErrorActionPreference = "Stop"
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    if (!(Test-Path -LiteralPath $Compiler)) { throw "Missing Inno Setup compiler: $Compiler" }
    $project = [xml](Get-Content -LiteralPath src\Ripple.csproj -Raw)
    $version = [version]$project.Project.PropertyGroup.Version
    $short = $version.ToString(2)
    $outputs = @()
    & .\native\build.cmd
    if ($LASTEXITCODE) { throw 'Native tests failed' }
    foreach ($kind in 'lite','full') {
        $dir = ".\dist\release\$kind"
        $standalone = ($kind -eq 'full').ToString().ToLowerInvariant()
        dotnet publish .\src\Ripple.csproj -c Release -r win-x64 --self-contained $standalone -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false -o $dir
        if ($LASTEXITCODE) { throw "Publish failed: $kind" }
        Copy-Item -LiteralPath .\packaging\README-PORTABLE.md -Destination "$dir\README.md"
        Copy-Item -LiteralPath .\LICENSE -Destination "$dir\LICENSE"
        $base = (Resolve-Path -LiteralPath $dir).Path
        $expected = @('LICENSE','README.md','Ripple.exe','mic\MicSetup.ps1','mic\RippleMic.dll','licenses\NAudio-LICENSE.txt','licenses\TagLibSharp-LICENSE.txt','licenses\Speech-LICENSE.txt','speech\tokens.txt','speech\encoder.onnx','speech\decoder.onnx','speech\joiner.onnx')
        $actual = @(Get-ChildItem -LiteralPath $base -File -Force -Recurse | ForEach-Object { [IO.Path]::GetRelativePath($base,$_.FullName) })
        if (Compare-Object $expected $actual) { throw "Unexpected file list at $base" }
        if ($kind -eq 'lite') {
            $zip = ".\dist\Ripple-$short-win-x64.zip"
            $setup = ".\dist\Ripple-$version-setup-lite-x64.exe"
            & $Compiler /Qp /DMyLite=1 .\installer\Ripple.iss
        } else {
            $zip = ".\dist\Ripple-$short-portable-win-x64.zip"
            $setup = ".\dist\Ripple-$version-setup-x64.exe"
            & $Compiler /Qp .\installer\Ripple.iss
        }
        if ($LASTEXITCODE) { throw "Installer failed: $kind" }
        Compress-Archive -Path "$dir\*" -DestinationPath $zip -Force
        $outputs += $zip,$setup
    }
    foreach ($path in $outputs) {
        $hash = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()
        "$hash  $(Split-Path -Leaf $path)" | Set-Content -LiteralPath "$path.sha256" -Encoding ascii
        Get-Item -LiteralPath $path | Select-Object Name,Length
    }
} finally { Pop-Location }
