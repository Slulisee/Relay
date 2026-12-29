[CmdletBinding()]
param([ValidateRange(1024,65536)][int]$Blocks=8192)
$ErrorActionPreference='Stop'
if($Blocks%4){throw 'Use a multiple of four callback blocks'}
$root=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$out=Join-Path $root 'out\Test\VoiceTiming'
New-Item -ItemType Directory -Force -Path $out | Out-Null
$finder=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs=& $finder -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if(!$vs){throw 'Visual C++ x64 compiler required'}
$vc=Join-Path $vs 'VC\Auxiliary\Build\vcvars64.bat'
$cl='cl /nologo /std:c++20 /utf-8 /EHsc /permissive- /O2 /MT /W4 /wd4324 /fp:precise /DNOMINMAX /DWIN32_LEAN_AND_MEAN /DUNICODE /D_UNICODE /D_WIN32_WINNT=0x0A00 /I..\..\..'
$build=@(
    "call ""$vc"" >nul",
    "cd /d ""$out""",
    "$cl ..\..\..\tests\VoiceTimingQuality.cpp /Fe:VoiceTimingQuality.exe",
    "$cl ..\..\..\Mixer.cpp ..\..\..\Streaming.cpp ..\..\..\tests\VoiceTiming.cpp /Fe:VoiceTiming.exe /link /DEBUG:NONE /OPT:REF /OPT:ICF"
)
& $env:ComSpec /d /s /c ($build -join ' && ')
if($LASTEXITCODE){throw 'Voice timing test build failed'}
Push-Location -LiteralPath $out
try{
    & '.\VoiceTimingQuality.exe' | Tee-Object -FilePath 'quality.txt'
    if($LASTEXITCODE){throw 'DSP regression failed'}
    & '.\VoiceTiming.exe' $Blocks | Tee-Object -FilePath 'timing.txt'
    if($LASTEXITCODE -eq 2){throw 'Voice timing budget exceeded. Inspect profiles.csv for every result.'}
    if($LASTEXITCODE){throw 'Voice timing test failed'}
    Write-Output "Profiles saved to $out\profiles.csv"
}finally{Pop-Location}
