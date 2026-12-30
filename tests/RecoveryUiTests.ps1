[CmdletBinding()]
param([ValidateSet("Release","Test","Debug","RelWithDebInfo")][string]$NativeConfig='Release',
      [string]$OutDir='build\mute-recovery-ui',[switch]$Frames,[switch]$CompileOnly)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir $OutDir
$engine=Join-Path $root "native\out\$NativeConfig\RelayEngine.exe"
if(!(Test-Path -LiteralPath $engine)){throw 'Build the native engine for simulated recovery first.'}
Copy-Item -LiteralPath $engine -Destination $dest -Force
$common='/nologo','/target:exe','/platform:x64','/langversion:7.3','/utf8output','/codepage:65001','/optimize+','/deterministic'
& $compiler @common /main:Relay.RecoveryUiTests "/out:$dest\RecoveryUiTests.exe" $refs $src "$root\tests\RecoveryUiTests.cs"
if($LASTEXITCODE){throw 'Muted recovery UI fixture failed to compile'}
if(!$CompileOnly){
    $options=if($Frames){'--frames'}else{$null}
    & "$dest\RecoveryUiTests.exe" $options | Tee-Object -FilePath "$dest\RecoveryUiTests.txt"
    if($LASTEXITCODE){throw 'Muted recovery UI checks failed'}
}
