[CmdletBinding()]
param([switch]$CompileOnly)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\assist'
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.AssistedTests "/out:$dest\AssistedTests.exe" $refs $src "$root\tests\AssistedTests.cs"
if($LASTEXITCODE){throw 'Assisted editing compile failed'}
if(!$CompileOnly){
  & "$dest\AssistedTests.exe"
  if($LASTEXITCODE){throw 'Assisted editing tests failed'}
}
