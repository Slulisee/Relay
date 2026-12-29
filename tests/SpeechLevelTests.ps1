[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\speech-fixture'
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.SpeechLevelTests "/out:$dest\SpeechLevelTests.exe" $refs $src "$root\tests\SpeechLevelTests.cs"
if($LASTEXITCODE){throw 'Speech reference tests failed to compile'}
& "$dest\SpeechLevelTests.exe"
if($LASTEXITCODE){throw 'Speech reference tests failed'}
