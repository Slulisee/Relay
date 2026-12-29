[CmdletBinding()]
param([switch]$CompileOnly,[ValidateSet('Release','RelWithDebInfo','Test')][string]$NativeConfig='Release')
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\voice-hold'
foreach($file in 'RelayEngine.exe','RelayNeural.exe'){
    $binary=Join-Path $root "native\out\$NativeConfig\$file"
    if(!(Test-Path -LiteralPath $binary)){throw "Build native\build.ps1 -Config $NativeConfig first."}
    Copy-Item -LiteralPath $binary -Destination $dest -Force
}
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.VoiceHoldTests "/out:$dest\VoiceHoldTests.exe" $refs $src "$root\tests\VoiceHoldTests.cs"
if($LASTEXITCODE){throw 'Voice hold test compile failed'}
if(!$CompileOnly){
    & "$dest\VoiceHoldTests.exe" | Tee-Object -FilePath "$dest\voice-hold.txt"
    if($LASTEXITCODE){throw 'Voice hold test failed'}
}
