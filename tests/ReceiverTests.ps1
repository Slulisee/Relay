[CmdletBinding()]
param([switch]$CompileOnly,[string]$Binary)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
if(!$Binary){
$dest=Join-Path $root 'build\receiver'
New-Item -ItemType Directory -Force -Path $dest | Out-Null
$finder=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs=& $finder -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (!$vs) {throw 'MSVC x64 C++ Build Tools not found'}
$vc=Join-Path $vs 'VC\Auxiliary\Build\vcvars64.bat'
$cl="cl /nologo /std:c++20 /utf-8 /EHsc /permissive- /O2 /MT /W4 /wd4324 /fp:precise /DNOMINMAX /DWIN32_LEAN_AND_MEAN /DUNICODE /D_UNICODE /D_WIN32_WINNT=0x0A00"
$commands=@("call ""$vc"" >nul","cd /d ""$dest""",
    "$cl ..\..\native\receiver\Receiver.cpp /Fe:RelayReceiver.exe /link /DEBUG:NONE /OPT:REF /OPT:ICF")
& $env:ComSpec /d /s /c ($commands -join ' && ')
if($LASTEXITCODE){throw 'Receiver build failed'}
$Binary=Join-Path $dest 'RelayReceiver.exe'
}
if(!$CompileOnly){
    $Binary=(Resolve-Path -LiteralPath $Binary).Path
    & python "$root\tests\ReceiverTests.py" $Binary
    if($LASTEXITCODE){throw 'Receiver fixtures failed'}
}
