[CmdletBinding()]
param([switch]$CompileOnly)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\relink'
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.RelinkTests "/out:$dest\RelinkTests.exe" $refs $src "$root\tests\RelinkTests.cs"
if($LASTEXITCODE){throw 'Relink test compilation failed'}
if(!$CompileOnly){
    if(!(Test-Path -LiteralPath "$dest\RelayCodec.exe")){throw 'Build the Release codec first.'}
    & "$dest\RelinkTests.exe" | Tee-Object -FilePath "$dest\relink.txt"
    if($LASTEXITCODE){throw 'Relink tests failed'}
}
