[CmdletBinding()]
param([string]$Config='Test',[switch]$UseBuiltEngine,[switch]$CompileOnly)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\lifecycleChecks'
if($UseBuiltEngine){
    if($Config -notin 'Release','Test','Debug','RelWithDebInfo'){throw 'Invalid native build configuration'}
    Copy-Item -LiteralPath "$root\native\out\$Config\RelayEngine.exe" -Destination $dest -Force
}else{
    $vc=Join-Path $vs 'VC\Auxiliary\Build\vcvars64.bat'
    $cl='cl /nologo /std:c++20 /utf-8 /EHsc /permissive- /O2 /MT /W4 /wd4324 /fp:precise /DNOMINMAX /DWIN32_LEAN_AND_MEAN /DUNICODE /D_UNICODE /D_WIN32_WINNT=0x0A00 /I..\..\native'
    $command="call ""$vc"" >nul && cd /d ""$dest"" && $cl /DRELAY_STANDALONE=1 ..\..\native\Vm.cpp ..\..\native\Main.cpp ..\..\native\Commands.cpp ..\..\native\Mixer.cpp ..\..\native\Streaming.cpp ..\..\native\standalone\Standalone.cpp /Fe:RelayEngine.exe /link /DEBUG:NONE /OPT:REF /OPT:ICF advapi32.lib ole32.lib uuid.lib avrt.lib propsys.lib wtsapi32.lib user32.lib"
    & $env:ComSpec /d /s /c $command
    if($LASTEXITCODE){throw 'Native engine compilation failed'}
}
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.EngineLifetimeTests "/out:$dest\EngineLifetimeTests.exe" $refs $src "$root\tests\EngineLifetimeTests.cs"
if($LASTEXITCODE){throw 'Engine lifetime harness compilation failed'}
if(!$CompileOnly){
    & "$dest\EngineLifetimeTests.exe"
    if($LASTEXITCODE){throw 'Engine lifetime tests failed'}
}
