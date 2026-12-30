[CmdletBinding()]
param([switch]$CompileOnly)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\pad-identity'
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.PadIdentityTests "/out:$dest\PadIdentityTests.exe" $refs $src "$root\tests\PadIdentityTests.cs"
if($LASTEXITCODE){throw 'Pad identity test compilation failed'}
if(!$CompileOnly){
    if(!(Test-Path -LiteralPath "$dest\RelayCodec.exe")){throw 'Build the Release codec first.'}
    & "$dest\PadIdentityTests.exe" | Tee-Object -FilePath "$dest\pad-identity.txt"
    if($LASTEXITCODE){throw 'Pad identity tests failed'}
}
