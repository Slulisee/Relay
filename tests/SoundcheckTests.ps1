[CmdletBinding()]
param([string]$OutDir='build\soundcheck',[switch]$Frames,[switch]$CompileOnly)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir $OutDir
foreach($binary in 'RelayEngine.exe','RelayNeural.exe'){
    if(!(Test-Path -LiteralPath (Join-Path $dest $binary))){throw 'Build native Release before testing headphones.'}
}
$common='/nologo','/target:exe','/platform:x64','/langversion:7.3','/utf8output','/codepage:65001','/optimize+','/deterministic'
& $compiler @common /main:Relay.SoundcheckTests "/out:$dest\SoundcheckTests.exe" $refs $src "$root\tests\SoundcheckTests.cs"
if($LASTEXITCODE){throw 'Soundcheck fixture failed to compile'}
if(!$CompileOnly){
    $options=if($Frames){'--frames'}else{$null}
    & "$dest\SoundcheckTests.exe" $options | Tee-Object -FilePath "$dest\SoundcheckTests.txt"
    if($LASTEXITCODE){throw 'Soundcheck checks failed'}
}
