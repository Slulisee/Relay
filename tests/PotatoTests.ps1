[CmdletBinding()]
param([switch]$NoCompile)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$target=Join-Path $root 'build\potato-fixture'
$null=New-Item $target -ItemType Directory -Force
$finder=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs=& $finder -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (!$vs) {throw 'MSVC x64 C++ Build Tools not found'}
if(!$NoCompile){
    $vc=Join-Path $vs 'VC\Auxiliary\Build\vcvars64.bat'
    $cl='cl /nologo /std:c++20 /utf-8 /EHsc /permissive- /O2 /MT /W4 /wd4324 /fp:precise /DNOMINMAX /DWIN32_LEAN_AND_MEAN /DUNICODE /D_UNICODE /D_WIN32_WINNT=0x0A00 /DRELAY_VM_FIXTURE=1 /I..\..\native'
    $command="call ""$vc"" >nul && cd /d ""$target"" && $cl ..\..\tests\PotatoTests.cpp ..\..\native\Vm.cpp ..\..\native\Commands.cpp ..\..\native\Mixer.cpp ..\..\native\Streaming.cpp /Fe:PotatoTests.exe /link /DEBUG:NONE /OPT:REF /OPT:ICF advapi32.lib ole32.lib uuid.lib user32.lib"
    & $env:ComSpec /d /s /c $command
    if($LASTEXITCODE){throw 'Potato fixture compilation failed'}
}
& "$target\PotatoTests.exe"
if($LASTEXITCODE){throw 'Potato fixture failed'}
