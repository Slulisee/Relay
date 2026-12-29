[CmdletBinding()]
param([switch]$CompileOnly,[switch]$OfflineOnly,[ValidateSet('Release','RelWithDebInfo','Test')][string]$NativeConfig='Release')
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\listening'
foreach($file in 'RelayEngine.exe','RelayNeural.exe'){
    $binary=Join-Path $root "native\out\$NativeConfig\$file"
    if(!(Test-Path -LiteralPath $binary)){throw "Build native\build.ps1 -Config $NativeConfig first."}
    Copy-Item -LiteralPath $binary -Destination $dest -Force
}
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.ListeningTests "/out:$dest\ListeningTests.exe" $refs $src "$root\tests\ListeningTests.cs"
if($LASTEXITCODE){throw 'Listening test compile failed'}
if(!$CompileOnly){
    $flags=@()
    if($OfflineOnly){$flags+='--offline'}
    & "$dest\ListeningTests.exe" @flags | Tee-Object -FilePath "$dest\listening-test.txt"
    if($LASTEXITCODE){throw 'Listening test failed'}
}
