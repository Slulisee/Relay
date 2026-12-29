[CmdletBinding()]
param([switch]$CompileOnly)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\libraryChecks'
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.LibraryTests "/out:$dest\LibraryTests.exe" $refs $src "$root\tests\LibraryTests.cs"
if($LASTEXITCODE){throw 'Library test compile failed'}
if(!$CompileOnly){
  & "$dest\LibraryTests.exe"
  if($LASTEXITCODE){throw 'Library tests failed'}
}
