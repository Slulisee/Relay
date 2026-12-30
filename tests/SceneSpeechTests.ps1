[CmdletBinding()]
param([switch]$CompileOnly,[string]$NativeConfig='Release',[string]$EngineDirectory='')
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\scene-speech'
if(!$EngineDirectory){$EngineDirectory=Join-Path $root "native\out\$NativeConfig"}
$binary=Join-Path $EngineDirectory 'RelayEngine.exe'
if(!(Test-Path -LiteralPath $binary)){throw 'Build the current native audio engine first.'}
Copy-Item -LiteralPath $binary -Destination $dest -Force
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.SceneSpeechTests "/out:$dest\SceneSpeechTests.exe" $refs $src "$root\tests\SceneSpeechTests.cs"
if($LASTEXITCODE){throw 'Scene speech test compile failed'}
if(!$CompileOnly){
    & "$dest\SceneSpeechTests.exe" | Tee-Object -FilePath "$dest\scene-speech.txt"
    if($LASTEXITCODE){throw 'Scene speech tests failed'}
}
