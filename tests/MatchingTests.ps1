[CmdletBinding()]
param([switch]$CompileOnly,[ValidateSet('Release','RelWithDebInfo','Test')][string]$NativeConfig='Release')
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\matchlevels'
foreach($file in 'RelayEngine.exe','RelayNeural.exe','RelayReceiver.exe'){
    $binary=Join-Path $root "native\out\$NativeConfig\$file"
    if(!(Test-Path -LiteralPath $binary)){throw "Build native\build.ps1 -Config $NativeConfig first."}
    Copy-Item -LiteralPath $binary -Destination $dest -Force
}
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.MatchingTests "/out:$dest\MatchingTests.exe" $refs $src "$root\tests\MatchingTests.cs"
if($LASTEXITCODE){throw 'Matching test compile failed'}
if(!$CompileOnly){
    $flags=@()

    & "$dest\MatchingTests.exe" @flags | Tee-Object -FilePath "$dest\matchlevels-test.txt"
    if($LASTEXITCODE){throw 'Matching test failed'}
}
