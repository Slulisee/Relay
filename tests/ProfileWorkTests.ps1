[CmdletBinding()]
param([switch]$RequireSpeech)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\profile-work'
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.ProfileWorkTests "/out:$dest\ProfileWorkTests.exe" $refs $src "$root\tests\ProfileWorkTests.cs"
if($LASTEXITCODE){throw 'Profile tests failed to compile'}
$flags=@()
if($RequireSpeech){$flags+='--require-speech'}
& "$dest\ProfileWorkTests.exe" @flags
if($LASTEXITCODE){throw 'Profile tests failed'}
