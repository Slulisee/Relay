[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$target=Join-Path $root 'build\cancellation'
$null=New-Item -ItemType Directory -Force -Path $target
$finder=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs=& $finder -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if(!$vs){throw 'MSVC x64 C++ Build Tools not found'}
$vc=Join-Path $vs 'VC\Auxiliary\Build\vcvars64.bat'
$cl='cl /nologo /std:c++20 /utf-8 /EHsc /permissive- /O2 /MT /W4 /wd4324 /fp:precise /DNOMINMAX /DWIN32_LEAN_AND_MEAN /DUNICODE /D_UNICODE /D_WIN32_WINNT=0x0A00 /I..\..\native'
$command=@(
    "cd /d ""$target""",
    "set ""TEMP=$target""",
    "set ""TMP=$target""",
    "call ""$vc"" >nul",
    "$cl ..\..\native\tests\CancelTests.cpp ..\..\native\Mixer.cpp ..\..\native\Streaming.cpp /Fe:CancelTests.exe /link /DEBUG:NONE /OPT:REF /OPT:ICF"
)
& $env:ComSpec /d /s /c ($command -join ' && ')
if($LASTEXITCODE){throw 'Cancellation fixture compilation failed'}
& "$target\CancelTests.exe"
if($LASTEXITCODE){throw 'Cancellation fixture failed'}
