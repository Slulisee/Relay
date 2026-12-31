[CmdletBinding()]
param([switch]$CompileOnly,[ValidateSet('Release','RelWithDebInfo','Test')][string]$NativeConfig='Release')
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\pad-revision'
foreach ($name in 'RelayEngine.exe','RelayCodec.exe') {
    $binary=Join-Path $root "native\out\$NativeConfig\$name"
    if(!(Test-Path -LiteralPath $binary)){throw "Build native\build.ps1 -Config $NativeConfig first."}
    Copy-Item -LiteralPath $binary -Destination $dest -Force
}
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.PadRevisionTests "/out:$dest\PadRevisionTests.exe" $refs $src "$root\tests\PadRevisionTests.cs"
if($LASTEXITCODE){throw 'Pad revision test compilation failed'}
if(!$CompileOnly){
    & "$dest\PadRevisionTests.exe" | Tee-Object -FilePath "$dest\pad-revision.txt"
    if($LASTEXITCODE){throw 'Pad revision tests failed'}
}
