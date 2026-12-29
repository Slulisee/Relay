[CmdletBinding()]
param([switch]$SkipBuild)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$src=Join-Path $root 'build\Relay'
$dest=Join-Path $root 'dist'
if(!$SkipBuild){& "$PSScriptRoot\Build.ps1"}
$vswhere=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs=& $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
$compiler=Join-Path $vs 'MSBuild\Current\Bin\Roslyn\csc.exe'
$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
New-Item -ItemType Directory -Force -Path $dest | Out-Null
$zip=Join-Path $dest 'Relay-Windows-x64.zip'
$setup=Join-Path $dest 'RelaySetup.exe'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
& "$PSScriptRoot\Build-Vst.ps1" -OutDir 'build\Relay'
$files='Relay.exe','RelayVst.exe','LICENSE-Steinberg.txt','RelayEngine.exe','RelayCapture.exe','RelayCodec.exe','RelayNeural.exe','RelayRouteCheck.exe','RelayStems.exe','RelayReceiver.exe','Relay.ico','LICENSE','README.md','NOTICE.md','Handbook.md'
foreach($n in $files){if(!(Test-Path -LiteralPath "$src\$n" -PathType Leaf)){throw "Missing $n"}}
$fs=[IO.File]::Create($zip)
try{
  $archive=[IO.Compression.ZipArchive]::new($fs,[IO.Compression.ZipArchiveMode]::Create,$true)
  try {
    foreach($n in $files){ [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,"$src\$n",$n,[IO.Compression.CompressionLevel]::Optimal) | Out-Null }
  } finally { $archive.Dispose() }
} finally { $fs.Dispose() }
$libs='System','System.Core','System.Xml','System.Drawing','System.Windows.Forms','System.IO.Compression','System.IO.Compression.FileSystem','Microsoft.CSharp'
$refs=$libs | ForEach-Object { "/r:$fx\$_.dll" }
& $compiler /nologo /target:winexe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic "/win32icon:$src\Relay.ico" "/resource:$zip,Payload" "/out:$setup" $refs "$root\installer\Setup.cs"
if($LASTEXITCODE){throw 'Installer compilation failed'}
$test=Start-Process -FilePath $setup -ArgumentList '/test' -WindowStyle Hidden -PassThru -Wait
if ($test.ExitCode -ne 0){throw "Installer isolated test failed $($test.ExitCode)"}
Write-Output 'PASS install / reinstall / Start shortcut / remove / preserve unrelated file (isolated)'
$assets=@($zip,$setup)
if(Test-Path -LiteralPath "$dest\Relay.streamDeckPlugin"){$assets+="$dest\Relay.streamDeckPlugin"}
$lines=foreach($file in $assets){"$((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant())  $([IO.Path]::GetFileName($file))"}
$lines | Set-Content -LiteralPath "$dest\SHA256SUMS.txt" -Encoding ASCII
$lines
