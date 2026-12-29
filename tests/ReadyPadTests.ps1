[CmdletBinding()]
param([switch]$CompileOnly,[ValidateSet('Release','RelWithDebInfo','Test')][string]$NativeConfig='Release')
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\readypad'
foreach($file in 'RelayEngine.exe','RelayNeural.exe'){
    $binary=Join-Path $root "native\out\$NativeConfig\$file"
    if(!(Test-Path -LiteralPath $binary)){throw "Build native\build.ps1 -Config $NativeConfig first."}
    Copy-Item -LiteralPath $binary -Destination $dest -Force
}
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.ReadyPadTests "/out:$dest\ReadyPadTests.exe" $refs $src "$root\tests\ReadyPadTests.cs"
if($LASTEXITCODE){throw 'Ready pad test compile failed'}
if(!$CompileOnly){
    $flags=@()

    & "$dest\ReadyPadTests.exe" @flags | Tee-Object -FilePath "$dest\readypad-test.txt"
    if($LASTEXITCODE){throw 'Ready pad test failed'}
}
