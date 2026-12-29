[CmdletBinding()]
param([string]$Configuration='Release',[switch]$Offline)
$ErrorActionPreference='Stop'
if ($Configuration -notin @('Test','Debug','Release','RelWithDebInfo')) { throw 'Expected a native build configuration.' }
$root=(Get-Item (Join-Path $PSScriptRoot '..')).FullName
$destination=Join-Path $root 'build\clipstudio-tests'
$null=New-Item -ItemType Directory -Force -Path $destination
$finder=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs=& $finder -latest -products '*' -requires Microsoft.Component.MSBuild -property installationPath
if (!$vs) { throw 'Visual Studio Build Tools with Roslyn required.' }
$csc=Join-Path $vs 'MSBuild\Current\Bin\Roslyn\csc.exe'
$fx=Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319'
$deps=@('WPF\PresentationFramework','WPF\PresentationCore','WPF\WindowsBase','WPF\System.Speech','System.Xaml','System.Web.Extensions','System.Windows.Forms','System.Drawing','System.IO.Compression','System.IO.Compression.FileSystem')
$refs=foreach ($dll in $deps){"/r:$fx\$dll.dll"}
$src=Get-ChildItem (Join-Path $root 'desktop') -Filter '*.cs' -File -Recurse
$exe=Join-Path $destination 'ClipStudioTests.exe'
& $csc /nologo /target:exe /platform:x64 /langversion:7.3 /codepage:65001 /optimize+ /main:Relay.ClipStudioTests "/out:$exe" @refs $src.FullName (Join-Path $PSScriptRoot 'ClipStudioTests.cs')
if ($LASTEXITCODE -ne 0) {throw "ClipStudio test compilation failed ($LASTEXITCODE)."}
if ($Offline) { & $exe --offline }
else {
    Copy-Item -LiteralPath (Join-Path $root "native\out\$Configuration\RelayEngine.exe") -Destination $destination -Force
    & $exe
}
if ($LASTEXITCODE -ne 0) {throw "ClipStudio tests failed ($LASTEXITCODE)."}
