[CmdletBinding()]
param([switch]$CompileOnly)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\storage-faults'
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.StorageFaultTests "/out:$dest\StorageFaultTests.exe" $refs $src "$root\tests\StorageFaultTests.cs"
if($LASTEXITCODE){throw 'Storage test compile failed'}
if(!$CompileOnly){
  & "$dest\StorageFaultTests.exe"
  if($LASTEXITCODE){throw 'Storage tests failed'}
}
