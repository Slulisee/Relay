[CmdletBinding()]
param([switch]$CompileOnly,[ValidateSet('Release','RelWithDebInfo','Test')][string]$NativeConfig='Release')
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\keep-ready'
foreach($file in 'RelayEngine.exe','RelayNeural.exe'){
    $binary=Join-Path $root "native\out\$NativeConfig\$file"
    if(!(Test-Path -LiteralPath $binary)){throw "Build native\build.ps1 -Config $NativeConfig first."}
    Copy-Item -LiteralPath $binary -Destination $dest -Force
}
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.KeepReadyTests "/out:$dest\KeepReadyTests.exe" $refs $src "$root\tests\KeepReadyTests.cs"
if($LASTEXITCODE){throw 'Ready pad test compile failed'}
if(!$CompileOnly){
    & python "$root\native\tests\PinCache.py" "$dest\RelayEngine.exe" ([Security.Principal.WindowsIdentity]::GetCurrent().User.Value)
    if($LASTEXITCODE){throw "Native reservation tests failed"}
    & "$dest\KeepReadyTests.exe" | Tee-Object -FilePath "$dest\keep-ready-test.txt"
    if($LASTEXITCODE){throw 'Ready pad test failed'}
}
