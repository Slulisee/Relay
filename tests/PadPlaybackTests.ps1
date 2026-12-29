[CmdletBinding()]
param([string]$Config='Test',[switch]$VisualOnly)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$bin="$root\native\out\$Config"
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\pad-playback'
if(!$VisualOnly){
  foreach($name in 'RelayEngine.exe','RelayNeural.exe'){
    Copy-Item -LiteralPath "$bin\$name" -Destination $dest -Force
  }
}
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.PadPlaybackTests "/out:$dest\PadPlaybackTests.exe" $refs $src "$root\tests\PadPlaybackTests.cs"
if($LASTEXITCODE){throw 'Pad playback tests failed to compile'}
$flags=@()
if($VisualOnly){$flags+='--visual-only'}
& "$dest\PadPlaybackTests.exe" @flags
if($LASTEXITCODE){throw 'Pad playback tests failed'}
