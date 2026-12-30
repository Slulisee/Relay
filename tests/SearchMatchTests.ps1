[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$root=(Get-Item (Join-Path $PSScriptRoot '..')).FullName
$destination=Join-Path $root ('build\search-match-tests\'+[guid]::NewGuid().ToString('N'))
$null=New-Item -ItemType Directory -Force -Path $destination
$finder=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs=& $finder -latest -products '*' -requires Microsoft.Component.MSBuild -property installationPath
if (!$vs) {throw 'Visual Studio Build Tools with Roslyn required.'}
$csc=Join-Path $vs 'MSBuild\Current\Bin\Roslyn\csc.exe'
$fx=Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319'
$deps=@('WPF\PresentationFramework','WPF\PresentationCore','WPF\WindowsBase','WPF\System.Speech','System.Xaml','System.Web.Extensions','System.Windows.Forms','System.Drawing','System.IO.Compression','System.IO.Compression.FileSystem')
$refs=foreach ($dll in $deps){"/r:$fx\$dll.dll"}
$src=Get-ChildItem (Join-Path $root 'desktop') -Filter '*.cs' -File -Recurse
$exe=Join-Path $destination 'SearchMatchTests.exe'
& $csc /nologo /target:exe /platform:x64 /langversion:7.3 /codepage:65001 /optimize+ /main:Relay.SearchMatchTests "/out:$exe" @refs $src.FullName (Join-Path $PSScriptRoot 'SearchMatchTests.cs')
if ($LASTEXITCODE) {throw 'Search checks did not compile.'}
& $exe
if ($LASTEXITCODE) {throw 'Search checks failed.'}
