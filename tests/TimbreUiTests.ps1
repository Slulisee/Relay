[CmdletBinding()]
param([string]$OutDir='build\timbre-ui',[switch]$Frames,[switch]$CompileOnly)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir $OutDir
foreach($binary in 'RelayEngine.exe','RelayNeural.exe'){
    if(!(Test-Path -LiteralPath (Join-Path $dest $binary))){throw 'Build native Release before testing timbres.'}
}
$common='/nologo','/target:exe','/platform:x64','/langversion:7.3','/utf8output','/codepage:65001','/optimize+','/deterministic'
& $compiler @common /main:Relay.TimbreUiTests "/out:$dest\TimbreUiTests.exe" $refs $src "$root\tests\TimbreUiTests.cs"
if($LASTEXITCODE){throw 'Timbre UI fixture failed to compile'}
if(!$CompileOnly){
    $options=if($Frames){'--frames'}else{$null}
    & "$dest\TimbreUiTests.exe" $options | Tee-Object -FilePath "$dest\TimbreUiTests.txt"
    if($LASTEXITCODE){throw 'Timbre UI checks failed'}
}
