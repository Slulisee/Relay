[CmdletBinding()]
param([ValidateSet("Release","Test","Debug","RelWithDebInfo")][string]$NativeConfig='Release',
      [ValidateSet('AppReplayTests','AppReplayUiTests')][string[]]$Only=@('AppReplayTests','AppReplayUiTests'),
      [switch]$Frames)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\app-replay-desktop'
$engine=Join-Path $root "native\out\$NativeConfig\RelayEngine.exe"
if(!(Test-Path -LiteralPath $engine)){throw 'Build the native engine for simulated replay first.'}
Copy-Item -LiteralPath $engine -Destination $dest -Force
$common='/nologo','/target:exe','/platform:x64','/langversion:7.3','/utf8output','/codepage:65001','/optimize+','/deterministic'
& $compiler @common /main:Relay.AppReplayHelper "/out:$dest\AppReplayHelper.exe" "$root\tests\AppReplayHelper.cs"
if($LASTEXITCODE){throw 'App replay fixture failed to compile'}
foreach($entry in $Only){
    & $compiler @common "/main:Relay.$entry" "/out:$dest\$entry.exe" $refs $src "$root\tests\$entry.cs"
    if($LASTEXITCODE){throw "$entry compile failed"}
    $options=if($Frames -and $entry -eq 'AppReplayUiTests'){'--frames'}else{$null}
    & "$dest\$entry.exe" $options | Tee-Object -FilePath "$dest\$entry.txt"
    if($LASTEXITCODE){throw "$entry failed"}
}
