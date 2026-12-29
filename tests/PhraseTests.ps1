[CmdletBinding()]
param([switch]$CompileOnly,[string]$NativeConfig='Release')
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\phraseTests'
foreach($file in 'RelayEngine.exe','RelayNeural.exe'){
    $binary=Join-Path $root "native\out\$NativeConfig\$file"
    if(!(Test-Path -LiteralPath $binary)){throw "Build native\build.ps1 -Config $NativeConfig first."}
    Copy-Item -LiteralPath $binary -Destination $dest -Force
}
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.PhraseTests "/out:$dest\PhraseTests.exe" $refs $src "$root\tests\PhraseTests.cs"
if($LASTEXITCODE){throw 'Phrase tests compile failed'}
$vc=Join-Path $vs 'VC\Auxiliary\Build\vcvars64.bat'
$cl="cl /nologo /std:c++20 /utf-8 /EHsc /permissive- /O2 /MT /W4 /wd4324 /fp:precise /DNOMINMAX /DWIN32_LEAN_AND_MEAN /DUNICODE /D_UNICODE /D_WIN32_WINNT=0x0A00 /I..\..\native"
$commands=@("call ""$vc"" >nul","cd /d ""$dest""",
    "$cl ..\..\native\Mixer.cpp ..\..\native\Streaming.cpp ..\..\tests\PhraseTests.cpp /Fe:PhraseNativeTests.exe /link /DEBUG:NONE /OPT:REF /OPT:ICF")
& $env:ComSpec /d /s /c ($commands -join ' && ')
if($LASTEXITCODE){throw 'Phrase native test compile failed'}
if(!$CompileOnly){
    & "$dest\PhraseNativeTests.exe" | Tee-Object -FilePath "$dest\phrase-native.txt"
    if($LASTEXITCODE){throw 'Phrase native tests failed'}
    & "$dest\PhraseTests.exe" | Tee-Object -FilePath "$dest\phrase-tests.txt"
    if($LASTEXITCODE){throw 'Phrase tests failed'}
}
