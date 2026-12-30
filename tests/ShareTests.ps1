[CmdletBinding()]
param([ValidateSet("Release","Test","Debug","RelWithDebInfo")][string]$NativeConfig='Release',
      [ValidateSet('ExportBoundary','PackManifest','SharePack','ShareUi')][string[]]$Only=@('ExportBoundary','PackManifest','SharePack','ShareUi'))
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\share-tests'
if('SharePack' -in $Only -or 'ShareUi' -in $Only){
    $binary=Join-Path $root "native\out\$NativeConfig\RelayEngine.exe"
    if(!(Test-Path -LiteralPath $binary)){throw 'Build the native engine for preview tests first.'}
    Copy-Item -LiteralPath $binary -Destination $dest -Force
}
foreach($test in $Only){
    $entry=$test+'Tests'
    & $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic "/main:Relay.$entry" "/out:$dest\$entry.exe" $refs $src "$root\tests\$entry.cs"
    if($LASTEXITCODE){throw "$entry compile failed"}
    & "$dest\$entry.exe" | Tee-Object -FilePath "$dest\$entry.txt"
    if($LASTEXITCODE){throw "$entry failed"}
}
