[CmdletBinding()]
param([switch]$CompileOnly,[string]$NativeConfig='Release',[string]$EngineDirectory='')
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\scene-ramp'
if(!$EngineDirectory){$EngineDirectory=Join-Path $root "native\out\$NativeConfig"}
$binary=Join-Path $EngineDirectory 'RelayEngine.exe'
if(!(Test-Path -LiteralPath $binary)){throw 'Build the current native audio engine first.'}
Copy-Item -LiteralPath $binary -Destination $dest -Force
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.SceneRampTests "/out:$dest\SceneRampTests.exe" $refs $src "$root\tests\SceneRampTests.cs"
if($LASTEXITCODE){throw 'Scene ramp test compile failed'}
if(!$CompileOnly){
    & "$dest\SceneRampTests.exe" | Tee-Object -FilePath "$dest\scene-ramp.txt"
    if($LASTEXITCODE){throw 'Scene ramp tests failed'}
}
