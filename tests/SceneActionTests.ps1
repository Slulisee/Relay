[CmdletBinding()]
param([switch]$CompileOnly,[string]$NativeConfig='Release')
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\scene-actions'
$binary=Join-Path $root "native\out\$NativeConfig\RelayEngine.exe"
if(!(Test-Path -LiteralPath $binary)){throw "Build native\build.ps1 -Config $NativeConfig first."}
Copy-Item -LiteralPath $binary -Destination $dest -Force
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.SceneActionTests "/out:$dest\SceneActionTests.exe" $refs $src "$root\tests\SceneActionTests.cs"
if($LASTEXITCODE){throw 'Scene action test compile failed'}
if(!$CompileOnly){
    & "$dest\SceneActionTests.exe" | Tee-Object -FilePath "$dest\scene-actions.txt"
    if($LASTEXITCODE){throw 'Scene action tests failed'}
}
