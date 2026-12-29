[CmdletBinding()]
param([string]$Config='Test')
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$probe=Join-Path $root "native\out\$Config\RelayRouteCheck.exe"
if(!(Test-Path -LiteralPath $probe)){throw "Run .\native\build.ps1 -Config $Config first."}
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\route-check-tests'
Copy-Item -LiteralPath $probe -Destination $dest -Force
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.RouteCheckTests "/out:$dest\RouteCheckTests.exe" $refs $src "$root\tests\RouteCheckTests.cs"
if($LASTEXITCODE){throw 'Route check harness compile failed'}
& "$dest\RouteCheckTests.exe"
if($LASTEXITCODE){throw 'Route check fixture tests failed'}
