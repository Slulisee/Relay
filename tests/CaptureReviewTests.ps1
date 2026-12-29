[CmdletBinding()]
param([switch]$CompileOnly,[ValidateSet('Release','RelWithDebInfo','Test')][string]$NativeConfig='Release')
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\capture-review'
$engine=Join-Path $root "native\out\$NativeConfig\RelayEngine.exe"
if(!(Test-Path -LiteralPath $engine)){throw "Build native\build.ps1 -Config $NativeConfig first."}
Copy-Item -LiteralPath $engine -Destination $dest -Force
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.CaptureReviewTests "/out:$dest\CaptureReviewTests.exe" $refs $src "$root\tests\CaptureReviewTests.cs"
if($LASTEXITCODE){throw 'Capture review test compile failed'}
if(!$CompileOnly){
    & "$dest\CaptureReviewTests.exe" | Tee-Object -FilePath "$dest\capture-review-test.txt"
    if($LASTEXITCODE){throw 'Capture review test failed'}
}
