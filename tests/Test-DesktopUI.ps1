[CmdletBinding()]
param([switch]$WithScenes)
$ErrorActionPreference = 'Stop'
$root = (Get-Item (Join-Path $PSScriptRoot '..')).FullName
$target = Join-Path $root 'build\ui-checks'
$null = New-Item -ItemType Directory -Force -Path $target
$vs = & "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products '*' -requires Microsoft.Component.MSBuild -property installationPath
if (!$vs) { throw 'MSBuild and Roslyn from Visual Studio Build Tools are required.' }
$csc = Join-Path $vs 'MSBuild\Current\Bin\Roslyn\csc.exe'
$fx = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319'
$deps = @('WPF\PresentationFramework','WPF\PresentationCore','WPF\WindowsBase','WPF\System.Speech','System.Xaml','System.Web.Extensions','System.Windows.Forms','System.Drawing','System.IO.Compression','System.IO.Compression.FileSystem')
$refs = foreach ($dll in $deps) { "/r:$fx\$dll.dll" }
$sources = @(Get-ChildItem (Join-Path $root 'desktop') -Filter '*.cs' -File -Recurse)
$guide=Join-Path $root 'build\Relay\Handbook.md'
if(!(Test-Path -LiteralPath $guide)){$guide=Join-Path $root 'docs\Handbook.md'}
Copy-Item -LiteralPath $guide -Destination $target -Force
$exe = Join-Path $target 'DesktopUiTests.exe'
$vstWorker = Join-Path $root 'build\Relay\RelayVst.exe'
if (Test-Path -LiteralPath $vstWorker) { Copy-Item -LiteralPath $vstWorker -Destination $target -Force }
& $csc /nologo /target:exe /platform:x64 /langversion:7.3 /codepage:65001 /optimize+ /main:Relay.UiProof "/out:$exe" @refs $sources.FullName (Join-Path $PSScriptRoot 'DesktopUiTests.cs')
if ($LASTEXITCODE -ne 0) { throw "Desktop UI test compilation failed ($LASTEXITCODE)." }
& $exe $target
if ($LASTEXITCODE -ne 0) { throw "Desktop UI tests failed ($LASTEXITCODE)." }
if ($WithScenes) {
    $engine = Join-Path $root 'native\out\Release\RelayEngine.exe'
    if (!(Test-Path -LiteralPath $engine)) { throw 'Build Relay with tools\Build.ps1 first.' }
    Copy-Item -LiteralPath $engine -Destination $target -Force
    $sceneTests = Join-Path $target 'SceneTests.exe'
    & $csc /nologo /target:exe /platform:x64 /langversion:7.3 /codepage:65001 /optimize+ /main:Relay.SceneTests "/out:$sceneTests" @refs $sources.FullName (Join-Path $PSScriptRoot 'SceneTests.cs')
    if ($LASTEXITCODE -ne 0) { throw "Scene test compilation failed ($LASTEXITCODE)." }
    & $sceneTests
    if ($LASTEXITCODE -ne 0) { throw "Scene tests failed ($LASTEXITCODE)." }
}
