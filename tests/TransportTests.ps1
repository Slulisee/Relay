[CmdletBinding()]
param([string]$Config='Test',[string]$AppDir)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$bin=if($AppDir){(Resolve-Path -LiteralPath $AppDir).Path}else{"$root\native\out\$Config"}
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\transport-tests'
foreach($name in 'RelayEngine.exe','RelayNeural.exe'){
  Copy-Item -LiteralPath "$bin\$name" -Destination $dest -Force
}
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.TransportTests "/out:$dest\TransportTests.exe" $refs $src "$root\tests\TransportTests.cs"
if($LASTEXITCODE){throw 'Transport tests failed to compile'}
& "$dest\TransportTests.exe"
if($LASTEXITCODE){throw 'Transport tests failed'}
