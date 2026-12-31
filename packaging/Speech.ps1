# Fetch once at build time. No downloads from Ripple at runtime.
$ErrorActionPreference='Stop'
$work=Join-Path $PSScriptRoot '..\native\bin\kws'
$out=Join-Path $PSScriptRoot '..\native\bin\speech'
$name='sherpa-onnx-kws-zipformer-zh-en-3M-2025-12-20'
$hash='68447f4fbc67e70eee3a93961f36e81e98f47aef73ce7e7ca00885c6cd3616a6'
$archive=Join-Path $work 'model.tar.bz2'
[void][IO.Directory]::CreateDirectory($work)
[void][IO.Directory]::CreateDirectory($out)
if(!(Test-Path -LiteralPath $archive) -or (Get-FileHash -LiteralPath $archive).Hash -ne $hash){
    Invoke-WebRequest -UseBasicParsing "https://github.com/k2-fsa/sherpa-onnx/releases/download/kws-models/$name.tar.bz2" -OutFile $archive
}
if((Get-FileHash -LiteralPath $archive).Hash -ne $hash){throw 'Speech model checksum mismatch'}
tar.exe -xf $archive -C $work
if($LASTEXITCODE){throw 'Speech model extraction failed'}
foreach($part in 'encoder','decoder','joiner'){
    $q=if($part -eq 'decoder'){''}else{'.int8'}
    Copy-Item -LiteralPath "$work\$name\$part-epoch-13-avg-2-chunk-8-left-64$q.onnx" -Destination "$out\$part.onnx"
}
Copy-Item -LiteralPath "$work\$name\tokens.txt" -Destination $out
Set-Content -LiteralPath "$out\ready" -Value $hash -Encoding ASCII
