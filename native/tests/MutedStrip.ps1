[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath "$PSScriptRoot\..\..").Path
$src=Join-Path $root 'native'
$out=Join-Path $root ('build\muted-strip-tests\'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $out | Out-Null
$finder=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs=& $finder -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if(!$vs){throw 'Visual C++ x64 compiler required'}
$vc=Join-Path $vs 'VC\Auxiliary\Build\vcvars64.bat'
$cl='cl /nologo /std:c++20 /utf-8 /EHsc /permissive- /O2 /MT /W4 /wd4324 /fp:precise /DNOMINMAX /DWIN32_LEAN_AND_MEAN /DUNICODE /D_UNICODE /D_WIN32_WINNT=0x0A00 /DRELAY_VM_FIXTURE=1'
$build=@(
    "call ""$vc"" >nul",
    "cd /d ""$out""",
    "$cl /I""$src"" ""$src\Vm.cpp"" ""$src\Commands.cpp"" ""$src\Mixer.cpp"" ""$src\Streaming.cpp"" ""$PSScriptRoot\MutedStrip.cpp"" /Fe:MutedStrip.exe /link /DEBUG:NONE /OPT:REF /OPT:ICF advapi32.lib ole32.lib uuid.lib user32.lib"
)
& $env:ComSpec /d /s /c ($build -join ' && ')
if($LASTEXITCODE){throw 'Muted strip test build failed'}
Push-Location -LiteralPath $out
try{
    & '.\MutedStrip.exe'
    if($LASTEXITCODE){throw 'Muted strip routing or playback test failed'}
}finally{Pop-Location}
