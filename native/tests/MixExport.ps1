[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$folder=Join-Path $root 'out\Test\MixExport'
New-Item -ItemType Directory -Force -Path $folder | Out-Null
$finder=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs=& $finder -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if(!$vs){throw 'Visual C++ x64 compiler required'}
$vc=Join-Path $vs 'VC\Auxiliary\Build\vcvars64.bat'
$cl='cl /nologo /std:c++20 /utf-8 /EHsc /permissive- /O2 /MT /W4 /wd4324 /fp:precise /DNOMINMAX /DWIN32_LEAN_AND_MEAN /DUNICODE /D_UNICODE /D_WIN32_WINNT=0x0A00 /DRELAY_MIX_EXPORT_TEST=1 /DRELAY_STANDALONE=1 /I..\..\..'
$build=@(
    "call ""$vc"" >nul",
    "cd /d ""$folder""",
    "$cl ..\..\..\Mixer.cpp ..\..\..\Streaming.cpp ..\..\..\Vm.cpp ..\..\..\Commands.cpp ..\..\..\standalone\Standalone.cpp ..\..\..\tests\MixExportTests.cpp /Fe:MixExportTests.exe /link /DEBUG:NONE /OPT:REF /OPT:ICF advapi32.lib ole32.lib uuid.lib avrt.lib propsys.lib wtsapi32.lib user32.lib"
)
& $env:ComSpec /d /s /c ($build -join ' && ')
if($LASTEXITCODE){throw 'Mix export test build failed'}
Push-Location -LiteralPath $folder
try{
    & '.\MixExportTests.exe'
    if($LASTEXITCODE){throw 'Mix export staging test failed'}
}finally{Pop-Location}
