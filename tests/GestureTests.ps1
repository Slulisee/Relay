[CmdletBinding()]
param([switch]$CompileOnly)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\gestureChecks'
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.GestureTests "/out:$dest\GestureTests.exe" $refs $src "$root\tests\GestureTests.cs"
if($LASTEXITCODE){throw 'Gesture test compile failed'}
if(!$CompileOnly){
  & "$dest\GestureTests.exe"
  if($LASTEXITCODE){throw 'Gesture tests failed'}
}
