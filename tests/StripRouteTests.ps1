[CmdletBinding()]
param([ValidateSet("Release","Test","Debug","RelWithDebInfo")][string]$NativeConfig='Release')
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\strip-route'
$binary=Join-Path $root "native\out\$NativeConfig\RelayEngine.exe"
if(!(Test-Path -LiteralPath $binary)){throw 'Build the current native audio engine first.'}
Copy-Item -LiteralPath $binary -Destination $dest -Force
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.StripRouteTests "/out:$dest\StripRouteTests.exe" $refs $src "$root\tests\StripRouteTests.cs" "$root\tests\SceneClockTests.cs"
if($LASTEXITCODE){throw 'Strip route test compile failed'}
& "$dest\StripRouteTests.exe" | Tee-Object -FilePath "$dest\strip-route.txt"
if($LASTEXITCODE){throw 'Strip route test failed'}
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.StripUiTests "/out:$dest\StripUiTests.exe" $refs $src "$root\tests\StripUiTests.cs"
if($LASTEXITCODE){throw 'Strip UI test compile failed'}
& "$dest\StripUiTests.exe" | Tee-Object -FilePath "$dest\strip-ui.txt"
if($LASTEXITCODE){throw 'Strip UI test failed'}
