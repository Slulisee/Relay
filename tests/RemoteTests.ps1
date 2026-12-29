[CmdletBinding()]
param([switch]$CompileOnly,[switch]$RequireWeb)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\remote'
if(!(Test-Path -LiteralPath (Join-Path $dest 'RelayEngine.exe'))){throw 'Build native\build.ps1 before running bridge tests.'}
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.RemoteTests "/out:$dest\RemoteTests.exe" $refs $src "$root\tests\RemoteTests.cs"
if($LASTEXITCODE){throw 'Bridge test compile failed'}
Copy-Item -LiteralPath "$root\tests\RemoteWeb.cjs" -Destination $dest -Force
Copy-Item -LiteralPath "$root\streamdeck\io.relay.audio.sdPlugin\plugin.js" -Destination $dest -Force
if(!$CompileOnly){
  $node=Get-Command node.exe -ErrorAction SilentlyContinue
  if($RequireWeb -and !$node){throw 'Use Node 22+ for web client tests.'}
  if($node){& "$dest\RemoteTests.exe" $node.Source}
  else {& "$dest\RemoteTests.exe"}
  if($LASTEXITCODE){throw 'Remote tests failed'}
}
