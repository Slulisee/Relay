[CmdletBinding()]
param([string]$OutDir='build\board-actions',[switch]$CompileOnly,[switch]$Frames)
$ErrorActionPreference='Stop'
$root=(Get-Item (Join-Path $PSScriptRoot '..')).FullName
$stage=[IO.Path]::GetFullPath([IO.Path]::Combine($root,$OutDir))
$null=New-Item -ItemType Directory -Force -Path $stage
$finder=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs=& $finder -latest -products '*' -requires Microsoft.Component.MSBuild -property installationPath
if(!$vs){throw 'Visual Studio Build Tools with Roslyn required.'}
$csc=Join-Path $vs 'MSBuild\Current\Bin\Roslyn\csc.exe'
$fx=Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319'
$deps=@('WPF\PresentationFramework','WPF\PresentationCore','WPF\WindowsBase','WPF\System.Speech','WPF\UIAutomationTypes','WPF\UIAutomationProvider','WPF\UIAutomationClient','System.Xaml','System.Web.Extensions','System.Windows.Forms','System.Drawing','System.IO.Compression','System.IO.Compression.FileSystem')
$refs=foreach($dll in $deps){"/r:$fx\$dll.dll"}
$src=Get-ChildItem (Join-Path $root 'desktop') -Filter '*.cs' -File -Recurse
$define=if($Frames){'/define:RELAY_ACCESS_LAYOUT,RELAY_ACCESS_FRAMES'}else{'/define:RELAY_ACCESS_LAYOUT'}
$exe=Join-Path $stage 'BoardActionsTests.exe'
& $csc /nologo /target:exe /platform:x64 /langversion:7.3 /codepage:65001 /optimize+ /main:Relay.KeyboardTrial $define "/out:$exe" @refs $src.FullName "$PSScriptRoot\KeyboardTests.cs" "$PSScriptRoot\BoardActionsTests.cs"
if($LASTEXITCODE){throw "Pad action trial compilation failed ($LASTEXITCODE)."}
if($CompileOnly){return}
Copy-Item -LiteralPath "$root\docs\Handbook.md" -Destination $stage -Force
& $exe
if($LASTEXITCODE){throw "Pad action trial failed ($LASTEXITCODE). See $stage\results.txt."}
