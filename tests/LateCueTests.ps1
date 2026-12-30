[CmdletBinding()]
param([switch]$CompileOnly,[ValidateSet('Release','RelWithDebInfo','Test')][string]$NativeConfig='Release')
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\latecue'
$binary=Join-Path $root "native\out\$NativeConfig\RelayEngine.exe"
if(!(Test-Path -LiteralPath $binary)){throw "Build native\build.ps1 -Config $NativeConfig first."}
Copy-Item -LiteralPath $binary -Destination $dest -Force
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.LateCueTests "/out:$dest\LateCueTests.exe" $refs $src "$root\tests\LateCueTests.cs"
if($LASTEXITCODE){throw 'Late cue test compile failed'}
if(!$CompileOnly){
    & "$dest\LateCueTests.exe" | Tee-Object -FilePath "$dest\late-cue-test.txt"
    if($LASTEXITCODE){throw 'Late cue test failed'}
}
