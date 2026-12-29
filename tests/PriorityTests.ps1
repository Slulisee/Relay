[CmdletBinding()]
param([string]$Config='Test',[string]$AppDir)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$bin=if($AppDir){(Resolve-Path -LiteralPath $AppDir).Path}else{"$root\native\out\$Config"}
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\priority-tests'
foreach($name in 'RelayEngine.exe','RelayNeural.exe'){
  Copy-Item -LiteralPath "$bin\$name" -Destination $dest -Force
}
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.PriorityTests "/out:$dest\PriorityTests.exe" $refs $src "$root\tests\PriorityTests.cs"
if($LASTEXITCODE){throw 'Priority tests failed to compile'}
& "$dest\PriorityTests.exe"
if($LASTEXITCODE){throw 'Priority tests failed'}
