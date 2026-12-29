[CmdletBinding()]
param([string]$Configuration='Release',[switch]$Offline,[switch]$LocalBuild,[string]$ModelFolder)
$ErrorActionPreference='Stop'
if ($Configuration -notin @('Test','Debug','Release','RelWithDebInfo')) { throw 'Expected a native build configuration.' }
$root=(Get-Item (Join-Path $PSScriptRoot '..')).FullName
$destination=Join-Path $root 'build\stem-tests'
$null=New-Item -ItemType Directory -Force -Path $destination
$finder=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs=& $finder -latest -products '*' -requires Microsoft.Component.MSBuild -property installationPath
if (!$vs) { throw 'Visual Studio Build Tools with Roslyn required.' }
$csc=Join-Path $vs 'MSBuild\Current\Bin\Roslyn\csc.exe'
$fx=Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319'
$deps=@('WPF\PresentationFramework','WPF\PresentationCore','WPF\WindowsBase','WPF\System.Speech','System.Xaml','System.Web.Extensions','System.Windows.Forms','System.Drawing','System.IO.Compression','System.IO.Compression.FileSystem')
$refs=foreach ($dll in $deps){"/r:$fx\$dll.dll"}
$src=Get-ChildItem (Join-Path $root 'desktop') -Filter '*.cs' -File -Recurse
$exe=Join-Path $destination 'StemTests.exe'
& $csc /nologo /target:exe /platform:x64 /langversion:7.3 /codepage:65001 /optimize+ /main:Relay.StemTests "/out:$exe" @refs $src.FullName (Join-Path $PSScriptRoot 'StemTests.cs')
if ($LASTEXITCODE -ne 0) {throw "Stem test compilation failed ($LASTEXITCODE)."}
if(!$ModelFolder){$ModelFolder=Join-Path $destination 'models'}
if ($LocalBuild) {
    $vc=Join-Path $vs 'VC\Auxiliary\Build\vcvars64.bat'
    $cl='cl /nologo /std:c++20 /utf-8 /EHsc /permissive- /O2 /MT /W4 /wd4324 /fp:precise /DNOMINMAX /DWIN32_LEAN_AND_MEAN /DUNICODE /D_UNICODE /D_WIN32_WINNT=0x0A00'
    $commands=@("call ""$vc"" >nul","cd /d ""$destination""","$cl ..\..\native\stems\main.cpp /Fe:RelayStems.exe /link windowsapp.lib")
    & $env:ComSpec /d /s /c ($commands -join ' && ')
    if ($LASTEXITCODE) {throw 'Native stem build failed'}
} else {
    Copy-Item -LiteralPath (Join-Path $root "native\out\$Configuration\RelayStems.exe") -Destination $destination -Force
}
if ($Offline) { & $exe $ModelFolder --offline }
else {
    Copy-Item -LiteralPath (Join-Path $root "native\out\$Configuration\RelayEngine.exe") -Destination $destination -Force
    & $exe $ModelFolder
}
if ($LASTEXITCODE -ne 0) {throw "Stem tests failed ($LASTEXITCODE)."}
