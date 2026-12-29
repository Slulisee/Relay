[CmdletBinding()]
param([switch]$CompileOnly,[ValidateSet('Release','RelWithDebInfo','Test')][string]$NativeConfig='Release')
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\talk-timing'
foreach($file in 'RelayEngine.exe','RelayNeural.exe'){
    $binary=Join-Path $root "native\out\$NativeConfig\$file"
    if(!(Test-Path -LiteralPath $binary)){throw "Build native\build.ps1 -Config $NativeConfig first."}
    Copy-Item -LiteralPath $binary -Destination $dest -Force
}
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.TalkTimingTests "/out:$dest\TalkTimingTests.exe" $refs $src "$root\tests\TalkTimingTests.cs"
if($LASTEXITCODE){throw 'Talk timing test compile failed'}
if(!$CompileOnly){
    & "$dest\TalkTimingTests.exe" | Tee-Object -FilePath "$dest\talk-timing-test.txt"
    if($LASTEXITCODE){throw 'Talk timing test failed'}
}
