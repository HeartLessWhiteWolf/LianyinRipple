#Requires -RunAsAdministrator
param([Parameter(Mandatory)][ValidateSet('Install','Remove','Refresh','Update')][string]$Action,[Parameter(Mandatory)][guid]$Device)
$ErrorActionPreference = 'Stop'
$folder = Join-Path $env:ProgramFiles 'RippleMic'
$dll = Join-Path $folder 'RippleMic.dll'
$bus = Join-Path $folder 'bus.bin'
$state = Join-Path $folder 'installation.json'
$log = Join-Path $folder 'setup.log'
$clsid = '{24DFCDDB-1AB2-4D23-B396-4A420CC9E291}'
$com = "SOFTWARE\Classes\CLSID\$clsid"
$apo = "SOFTWARE\Classes\AudioEngine\AudioProcessingObjects\$clsid"
$slot = '{d04e05a6-594b-4fb6-a80d-01af5eed7d1d},5'
$modes = '{d3993a3f-99c2-4402-b5ec-a92a0367664b},5'
$fx = 'SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Capture\'+$Device.ToString('B')+'\FxProperties'
$h = [Microsoft.Win32.Registry]::LocalMachine
$changed=$false
function Reset-RippleAudio {
 $deps=@((Get-Service -Name Audiosrv).DependentServices | Where-Object Status -eq Running | Select-Object -ExpandProperty Name)
 try {Restart-Service -Name AudioEndpointBuilder -Force -ErrorAction Stop}
 finally {
  if((Get-Service -Name AudioEndpointBuilder).Status -ne 'Running'){Start-Service -Name AudioEndpointBuilder}
  if((Get-Service -Name Audiosrv).Status -ne 'Running'){Start-Service -Name Audiosrv}
  foreach($dep in $deps){ Start-Service -Name $dep -ErrorAction Continue }
 }
}
function Remove-RippleBinding {
 $key=$h.OpenSubKey($fx,$true)
 if($key){
  if($key.GetValue($slot) -eq $clsid){
   $key.DeleteValue($slot,$false)
   if($createdModes -and (($key.GetValue($modes) -join ',') -eq ($supported -join ','))){$key.DeleteValue($modes,$false)}
  }
  $key.Dispose()
 }
 $h.DeleteSubKeyTree($com,$false)
 $h.DeleteSubKeyTree($apo,$false)
}
$supported=[string[]]@('{C18E2F7E-933D-4965-B7D1-1EEF228D2AF3}','{98951333-B9CD-48B1-A0A3-FF40682D73F7}','{4780004E-7133-41D8-8C74-660DADD2C0EE}','{B26FEB0D-EC94-477C-9494-D1AB8E753F6E}','{9E90EA20-B493-4FD1-A1A8-7E1361A956CF}')
[void][IO.Directory]::CreateDirectory($folder)
if((Get-Item -LiteralPath $folder).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Invalid folder'}
try {
 if(Test-Path -LiteralPath $state){
  $old=Get-Content -Raw -LiteralPath $state | ConvertFrom-Json
  if([guid]$old.device -ne $Device){throw 'Uninstall the existing endpoint first.'}
  $createdModes=$old.createdModes
  if($Action -eq 'Install'){throw 'Already installed.'}
  if($Action -eq 'Update'){
   if($h.OpenSubKey($fx).GetValue($slot) -ne $clsid){throw 'The previous binding is not available.'}
   $next=Join-Path $folder 'RippleMic-update.dll'
   Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'RippleMic.dll') -Destination $next -Force
   $backup=Join-Path $folder 'RippleMic-previous.dll'
   [IO.File]::Replace($next,$dll,$backup)
   Reset-RippleAudio
   "Updated $Device" | Set-Content -LiteralPath $log
   exit 0
  }
  if($Action -eq 'Refresh'){Reset-RippleAudio; exit 0}
  Remove-RippleBinding
  Reset-RippleAudio
  foreach($p in $dll,$bus,$state,(Join-Path $folder 'RippleMic-previous.dll')){if(Test-Path -LiteralPath $p){Remove-Item -LiteralPath $p -Force}}
 }elseif($Action -eq 'Install'){
  $ep=$h.OpenSubKey(($fx -replace '\\FxProperties$',''),$true)
  if(!$ep -or $ep.GetValue('DeviceState') -ne 1){throw 'Device is unavailable.'}
  $key=$h.OpenSubKey($fx,$true)
  if(!$key){$key=$ep.CreateSubKey('FxProperties')}
  if($null -ne $key.GetValue($slot) -or $null -ne $key.GetValue('{d04e05a6-594b-4fb6-a80d-01af5eed7d1d},13')){throw 'Existing stream effect. No changes made.'}
  if($h.OpenSubKey($com) -or $h.OpenSubKey($apo)){throw 'Class already registered.'}
  $createdModes=$null -eq $key.GetValue($modes)
  $changed=$true
  Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'RippleMic.dll') -Destination $dll -Force
  $stream=[IO.File]::Open($bus,'Create','ReadWrite','ReadWrite')
  $stream.SetLength(262208)
  $stream.Dispose()
  $acl=Get-Acl -LiteralPath $bus
  $acl.SetAccessRuleProtection($true,$false)
  foreach($sid in 'S-1-5-18','S-1-5-32-544','S-1-5-19',([Security.Principal.WindowsIdentity]::GetCurrent().User.Value)){
   $rights=if($sid -eq 'S-1-5-19'){'Read'}elseif($sid -in 'S-1-5-18','S-1-5-32-544'){'FullControl'}else{'Read,Write'}
   $acl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new([Security.Principal.SecurityIdentifier]::new($sid),$rights,'Allow'))
  }
  Set-Acl -LiteralPath $bus -AclObject $acl
  $c=$h.CreateSubKey("$com\InprocServer32")
  $c.SetValue('',$dll)
  $c.SetValue('ThreadingModel','Both')
  $c.Dispose()
  $k=$h.CreateSubKey($apo)
  $props=@{FriendlyName='Ripple Mic';Copyright='Ripple';MajorVersion=1;MinorVersion=0;Flags=15;MinInputConnections=1;MaxInputConnections=1;MinOutputConnections=1;MaxOutputConnections=1;MaxInstances=-1;NumAPOInterfaces=1;APOInterface0='{FD7F2B29-24D0-4B5C-B177-592C39F9CA10}'}
  foreach($n in $props.Keys){$k.SetValue($n,$props[$n])}
  $k.Dispose()
  @{device=$Device.ToString('B');createdModes=$createdModes} | ConvertTo-Json | Set-Content -LiteralPath $state -Encoding Ascii
  $key.SetValue($slot,$clsid)
  if($createdModes){$key.SetValue($modes,$supported,[Microsoft.Win32.RegistryValueKind]::MultiString)}
  $key.Dispose()
  Reset-RippleAudio
 }else{throw 'No installation found.'}
 "$Action OK $Device" | Set-Content -LiteralPath $log
 exit 0
}catch{
 "$_ at $($_.InvocationInfo.ScriptLineNumber)" | Set-Content -LiteralPath $log -Encoding UTF8
 if($changed){
  Remove-RippleBinding
  if(Test-Path -LiteralPath $state){Remove-Item -LiteralPath $state -Force}
  Reset-RippleAudio
 }
 exit 1
}


