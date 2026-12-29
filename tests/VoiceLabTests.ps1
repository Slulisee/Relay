[CmdletBinding()]
param([switch]$CompileOnly,[switch]$Cuda)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\lab'
foreach($component in 'RelayEngine.exe','RelayNeural.exe'){
  if(!(Test-Path -LiteralPath (Join-Path $dest $component))){throw 'Build native\build.ps1 before testing Voice lab.'}
}
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.VoiceLabTests "/out:$dest\VoiceLabTests.exe" $refs $src "$root\tests\VoiceLabTests.cs"
if($LASTEXITCODE){throw 'Voice lab test compile failed'}
if(!$CompileOnly){
  $flags=@()
  if($Cuda){$flags+='--cuda'}
  & python "$root\tests\VoiceLabNative.py" "$dest\RelayNeural.exe" @flags | Tee-Object -FilePath "$dest\lab-worker.txt"
  if($LASTEXITCODE){throw 'Voice lab worker checks failed'}
  & "$dest\VoiceLabTests.exe" @flags | Tee-Object -FilePath "$dest\lab-desktop.txt"
  if($LASTEXITCODE){throw 'Voice lab desktop checks failed'}
}
