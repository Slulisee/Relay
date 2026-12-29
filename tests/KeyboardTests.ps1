[CmdletBinding()]
param([switch]$CompileOnly,[switch]$PrivateEvidence)
$ErrorActionPreference='Stop'
$root=(Get-Item (Join-Path $PSScriptRoot '..')).FullName
$stage=Join-Path $root 'build\keyboard-tests'
if($PrivateEvidence){$stage=Join-Path $root 'verification\v061\Keyboard\artifacts'}
$null=New-Item -ItemType Directory -Force -Path $stage
$finder=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs=& $finder -latest -products '*' -requires Microsoft.Component.MSBuild -property installationPath
if (!$vs) { throw 'Visual Studio Build Tools with Roslyn required.' }
$csc=Join-Path $vs 'MSBuild\Current\Bin\Roslyn\csc.exe'
$fx=Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319'
$deps=@('WPF\PresentationFramework','WPF\PresentationCore','WPF\WindowsBase','WPF\System.Speech','WPF\UIAutomationTypes','WPF\UIAutomationProvider','WPF\UIAutomationClient','System.Xaml','System.Web.Extensions','System.Windows.Forms','System.Drawing','System.IO.Compression','System.IO.Compression.FileSystem')
$refs=foreach ($dll in $deps){"/r:$fx\$dll.dll"}
$src=Get-ChildItem (Join-Path $root 'desktop') -Filter '*.cs' -File -Recurse
$harness=Get-Item (Join-Path $PSScriptRoot 'KeyboardTests.cs')
$exe=Join-Path $stage 'KeyboardTrial.exe'
& $csc /nologo /target:exe /platform:x64 /langversion:7.3 /codepage:65001 /optimize+ /main:Relay.KeyboardTrial "/out:$exe" @refs $src.FullName $harness.FullName
if ($LASTEXITCODE -ne 0) {throw "Keyboard trial compilation failed ($LASTEXITCODE)."}
if ($CompileOnly){return}
& $exe
if ($LASTEXITCODE -ne 0) {throw "Keyboard trial failed ($LASTEXITCODE). Check $stage\results.txt."}
