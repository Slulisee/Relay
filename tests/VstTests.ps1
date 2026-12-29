[CmdletBinding()]
param([switch]$SkipNative)
$ErrorActionPreference='Stop'
if(!$SkipNative){& "$PSScriptRoot\..\tools\Build-Vst.ps1" -Fixture -OutDir 'build\vst-ui'}
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\vst-ui'
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.VstTests "/out:$dest\VstTests.exe" $refs $src "$root\tests\VstTests.cs"
if($LASTEXITCODE){throw 'VST harness compile failed'}
& "$dest\VstTests.exe" "$root\build\vst\Fixture.vst3"
if($LASTEXITCODE){throw 'VST harness failed'}
