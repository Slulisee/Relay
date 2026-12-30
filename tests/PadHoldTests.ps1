[CmdletBinding()]
param([switch]$CompileOnly,[ValidateSet('Release','RelWithDebInfo','Test')][string]$NativeConfig='Release')
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\pad-hold'
$binary=Join-Path $root "native\out\$NativeConfig\RelayEngine.exe"
if(!(Test-Path -LiteralPath $binary)){throw "Build native\build.ps1 -Config $NativeConfig first."}
Copy-Item -LiteralPath $binary -Destination $dest -Force
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.PadHoldTests "/out:$dest\PadHoldTests.exe" $refs $src "$root\tests\PadHoldTests.cs"
if($LASTEXITCODE){throw 'Held pad test compilation failed'}
if(!$CompileOnly){
    & "$dest\PadHoldTests.exe" | Tee-Object -FilePath "$dest\pad-hold.txt"
    if($LASTEXITCODE){throw 'Held pad tests failed'}
}
