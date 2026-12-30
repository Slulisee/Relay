[CmdletBinding()]
param([string]$OutDir='build\scene-stress',
      [ValidateSet('Release','RelWithDebInfo','Test')][string]$NativeConfig='Release',
      [switch]$CompileOnly,[switch]$Smoke)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$dest=[IO.Path]::GetFullPath([IO.Path]::Combine($root,$OutDir))
New-Item -ItemType Directory -Force -Path $dest | Out-Null
$binary=Join-Path $root "native\out\$NativeConfig\RelayEngine.exe"
if(!(Test-Path -LiteralPath $binary)){throw "Build native\build.ps1 -Config $NativeConfig first."}
Copy-Item -LiteralPath $binary -Destination $dest -Force
$vswhere=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs=& $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if(!$vs){throw 'Visual Studio Build Tools required'}
$compiler=Join-Path $vs 'MSBuild\Current\Bin\Roslyn\csc.exe'
$fx=Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319'
$libs='System','System.Core','System.Xml','System.Web.Extensions','System.Drawing','System.Windows.Forms','System.Xaml','System.IO.Compression','System.IO.Compression.FileSystem','Microsoft.CSharp','WPF\PresentationFramework','WPF\PresentationCore','WPF\WindowsBase','WPF\System.Speech'
$refs=$libs | ForEach-Object { "/r:$fx\$_.dll" }
$src=Get-ChildItem "$root\desktop" -Recurse -File -Filter '*.cs' | Sort-Object FullName | Select-Object -ExpandProperty FullName
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.SceneStress "/out:$dest\SceneStress.exe" $refs $src "$root\tests\SceneStress.cs"
if($LASTEXITCODE){throw 'Scene stress fixture did not compile'}
if(!$CompileOnly){
    $flags=@()
    $name='SceneStress'
    if($Smoke){$flags+='--smoke';$name+='-smoke'}
    & "$dest\SceneStress.exe" @flags | Tee-Object -FilePath "$dest\$name.txt"
    if($LASTEXITCODE){throw 'Held scene regression failed'}
}
