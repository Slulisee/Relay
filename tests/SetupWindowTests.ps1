[CmdletBinding()]
param([string]$SourceRoot=(Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference='Stop'
$src=(Resolve-Path -LiteralPath (Join-Path $SourceRoot 'installer\Setup.cs')).Path
$base=Split-Path -Parent $PSScriptRoot
$dest=Join-Path $base ('build\setup-window-'+[guid]::NewGuid().ToString('N'))
$exe=Join-Path $dest 'SetupWindowTests.exe'
$vswhere=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs=& $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if(!$vs){throw 'Visual Studio Build Tools required.'}
$csc=Join-Path $vs 'MSBuild\Current\Bin\Roslyn\csc.exe'
$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$libs='System','System.Core','System.Xml','System.Drawing','System.Windows.Forms','System.IO.Compression','System.IO.Compression.FileSystem','Microsoft.CSharp','Accessibility'
$refs=$libs | ForEach-Object { "/r:$fx\$_.dll" }
New-Item -ItemType Directory -Path $dest | Out-Null
try{
    & $csc /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:SetupWindowTests "/out:$exe" $refs $src "$PSScriptRoot\SetupWindowTests.cs"
    if($LASTEXITCODE){throw 'Setup window test build failed.'}
    & $exe
    if($LASTEXITCODE){throw "Setup window tests failed ($LASTEXITCODE)."}
}finally{
    if(Test-Path -LiteralPath "$exe.txt"){Remove-Item -LiteralPath "$exe.txt" -Force}
    if(Test-Path -LiteralPath $exe){Remove-Item -LiteralPath $exe -Force}
    if(!(Get-ChildItem -LiteralPath $dest -Force)){Remove-Item -LiteralPath $dest}
}
