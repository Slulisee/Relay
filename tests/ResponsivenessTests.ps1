[CmdletBinding()]
param([string]$Configuration='Release',[switch]$Offline,[switch]$Saturated,[switch]$Pressure,[ValidateSet("bench","seed","warm","legacy","faults")][string]$Mode="bench",[ValidatePattern("^[a-zA-Z0-9-]+$")][string]$Label="current")
$ErrorActionPreference='Stop'
if ($Configuration -notin @('Test','Debug','Release','RelWithDebInfo')) { throw 'Expected a native build configuration.' }
if ($Pressure -and ($Offline -or $Mode -in @('seed','faults'))) { throw 'Pressure requires a running synthetic engine.' }
$root=(Get-Item (Join-Path $PSScriptRoot '..')).FullName
$destination=Join-Path $root 'build\responsiveness-tests'
$null=New-Item -ItemType Directory -Force -Path $destination
$finder=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs=& $finder -latest -products '*' -requires Microsoft.Component.MSBuild -property installationPath
if (!$vs) { throw 'Visual Studio Build Tools with Roslyn required.' }
$csc=Join-Path $vs 'MSBuild\Current\Bin\Roslyn\csc.exe'
$fx=Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319'
$deps=@('WPF\PresentationFramework','WPF\PresentationCore','WPF\WindowsBase','WPF\System.Speech','System.Xaml','System.Web.Extensions','System.Windows.Forms','System.Drawing','System.IO.Compression','System.IO.Compression.FileSystem')
$refs=foreach ($dll in $deps){"/r:$fx\$dll.dll"}
$src=Get-ChildItem (Join-Path $root 'desktop') -Filter '*.cs' -File -Recurse
$exe=Join-Path $destination 'ResponsivenessTests.exe'
& $csc /nologo /target:exe /platform:x64 /langversion:7.3 /codepage:65001 /optimize+ /main:Relay.ResponsivenessTests "/out:$exe" @refs $src.FullName (Join-Path $PSScriptRoot 'ResponsivenessTests.cs') (Join-Path $PSScriptRoot 'StabilityTests.cs')
if ($LASTEXITCODE -ne 0) {throw "Responsiveness test compilation failed ($LASTEXITCODE)."}

if ($Mode -eq 'faults') {
    & $exe faults
    if ($LASTEXITCODE -ne 0) {throw "Cache tests failed ($LASTEXITCODE)."}
    return
}
if (!$Offline -and $Mode -ne 'seed') {
    Copy-Item -LiteralPath (Join-Path $root "native\out\$Configuration\RelayEngine.exe") -Destination $destination -Force
}
if ($Mode -ne 'warm') {
    & $exe seed $Label $Mode
    if ($LASTEXITCODE -ne 0) {throw "Responsiveness seed failed ($LASTEXITCODE)."}
}
if ($Mode -ne 'seed') {
    $run=if ($Pressure) {'pressure'} elseif ($Offline) {'offline'} else {'simulated'}
    $pace=if($Saturated){'saturated'}else{'normal'}
    & $exe $run $Label $pace
    if ($LASTEXITCODE -ne 0) {throw "Responsiveness tests failed ($LASTEXITCODE)."}
}
