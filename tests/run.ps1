# Test tones are audible. Use -Microphone only with all voice chats closed.
param([switch]$Microphone)
$ErrorActionPreference='Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
 dotnet build .\tests\Ripple.Tests.csproj -c Release
 if($LASTEXITCODE -ne 0){throw 'Test build failed.'}
 $exe=(Resolve-Path .\tests\bin\Release\net10.0-windows\Ripple.Tests.exe).Path
 if(Get-Process -Name Ripple -ErrorAction SilentlyContinue){throw "Exit Ripple before running tests."}
 $jobs=@('--verify tests','--test-speech tests\speech.log','--test-tap tests\isolation.log')
 if($Microphone){
  if(!(Test-Path -LiteralPath "$env:ProgramFiles\RippleMic\installation.json")){throw 'Install Ripple Mic first.'}
  $jobs+=@('--test-voice-mic tests\voice-mic.log','--test-mic tests\mic.log','--test-mix tests\mix.log')
 }
 foreach ($job in $jobs){
  $p=Start-Process -FilePath $exe -ArgumentList $job -WindowStyle Hidden -Wait -PassThru
  if($p.ExitCode -ne 0){throw "Failed: $job. Check tests/*.log"}
  "PASS $job"
 }
}finally{Pop-Location}
