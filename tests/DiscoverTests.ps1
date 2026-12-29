[CmdletBinding()]
param([switch]$CompileOnly,[switch]$RequireSpeech)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\discover'
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.DiscoverTests "/out:$dest\DiscoverTests.exe" $refs $src "$root\tests\DiscoverTests.cs"
if($LASTEXITCODE){throw 'Discover test compile failed'}
if(!$CompileOnly){
  $flags=@()
  if($RequireSpeech){$flags+='--require-speech'}
  & "$dest\DiscoverTests.exe" @flags
  if($LASTEXITCODE){throw 'Discover tests failed'}
}
