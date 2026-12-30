# Explicit endpoint required. Never uses the default endpoint or any mic.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Endpoint,[switch]$QuietPlayback,
      [string]$CaptureExe,[switch]$LongWindow)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$work=(New-Item -ItemType Directory -Force -Path (Join-Path $root 'build\replay-isolation')).FullName
if(!$CaptureExe){$CaptureExe=Join-Path $root 'native\out\Release\RelayCapture.exe'}
$CaptureExe=(Get-Item -LiteralPath $CaptureExe).FullName
$finder=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs=& $finder -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if(!$vs){throw 'Visual C++ x64 compiler required'}
$vc=Join-Path $vs 'VC\Auxiliary\Build\vcvars64.bat'
$cl='cl /nologo /std:c++20 /utf-8 /EHsc /permissive- /O2 /MT /W4 /fp:precise /DNOMINMAX /DWIN32_LEAN_AND_MEAN /DUNICODE /D_UNICODE /D_WIN32_WINNT=0x0A00'
$commands=@(
    "call ""$vc"" >nul",
    "cd /d ""$work""",
    "$cl ""$PSScriptRoot\ReplaySource.cpp"" /Fe:ReplaySource.exe"
)
& $env:ComSpec /d /s /c ($commands -join ' && ')
if($LASTEXITCODE){throw 'Render source build failed'}
$mode=if($QuietPlayback){'quiet'}else{'muted'}
$duration=if($LongWindow){'long'}else{'short'}
& python "$PSScriptRoot\ReplayIsolation.py" $CaptureExe "$work\ReplaySource.exe" $Endpoint $mode $duration
if($LASTEXITCODE){throw 'App replay isolation check failed'}
