[CmdletBinding()]
param([switch]$CompileOnly)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\signalChecks'
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.SignalTests "/out:$dest\SignalTests.exe" $refs $src "$root\tests\SignalTests.cs"
if($LASTEXITCODE){throw 'Signal test compile failed'}
if(!$CompileOnly){
  & "$dest\SignalTests.exe"
  if($LASTEXITCODE){throw 'Signal tests failed'}
}
