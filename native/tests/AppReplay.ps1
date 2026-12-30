[CmdletBinding()]
param([string]$OutDirectory='')
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath "$PSScriptRoot\..\..").Path
if(!$OutDirectory){$OutDirectory=Join-Path $root 'build\app-replay-tests'}
$work=New-Item -ItemType Directory -Force -Path (Join-Path $OutDirectory ([guid]::NewGuid().ToString('N')))
$out=$work.FullName
$finder=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs=& $finder -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if(!$vs){throw 'Visual C++ x64 compiler required'}
$vc=Join-Path $vs 'VC\Auxiliary\Build\vcvars64.bat'
$cl='cl /nologo /std:c++20 /utf-8 /EHsc /permissive- /O2 /MT /W4 /wd4324 /fp:precise /DNOMINMAX /DWIN32_LEAN_AND_MEAN /DUNICODE /D_UNICODE /D_WIN32_WINNT=0x0A00'
# Build the real helper for compile coverage. Execute only the offline fixture.
$build=@(
    "call ""$vc"" >nul",
    "cd /d ""$out""",
    "$cl ""$root\native\codec\AppCapture.cpp"" /Fe:RelayCapture.exe",
    "$cl ""$PSScriptRoot\AppReplay.cpp"" /Fe:AppReplayTests.exe"
)
& $env:ComSpec /d /s /c ($build -join ' && ')
if($LASTEXITCODE){throw 'App replay build failed'}
Push-Location -LiteralPath $out
try{
    & '.\AppReplayTests.exe'
    if($LASTEXITCODE){throw 'App replay ring tests failed'}
    & python "$PSScriptRoot\AppReplay.py" "$out\AppReplayTests.exe"
    if($LASTEXITCODE){throw 'App replay protocol tests failed'}
}finally{Pop-Location}
