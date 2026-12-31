[CmdletBinding()]
param([string]$Config="Release", [switch]$SkipTest, [switch]$UseCMake)
$ErrorActionPreference='Stop'
if ($Config -notin @('Debug','Release','RelWithDebInfo','Test')) {throw 'Expected Debug, Release, Test or RelWithDebInfo'}
$finder=Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs=& $finder -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (!$vs) {throw 'MSVC x64 C++ Build Tools not found'}
$vc=Join-Path $vs 'VC\Auxiliary\Build\vcvars64.bat'
$cmake=Join-Path $vs 'Common7\IDE\CommonExtensions\Microsoft\CMake\CMake\bin\cmake.exe'
$ninja=Join-Path $vs 'Common7\IDE\CommonExtensions\Microsoft\CMake\Ninja\ninja.exe'
if(!(Test-Path -LiteralPath $cmake) -or !(Test-Path -LiteralPath $ninja)) {
  throw 'Install C++ CMake tools for Windows in Visual Studio Installer. RelayCodec needs CMake and Ninja.'
}
$target=(Join-Path $PSScriptRoot "out\$Config").Replace('\','/')
$build=(Join-Path $PSScriptRoot "out\ninja-$Config").Replace('\','/')
$commands=@(
  "call ""$vc"" >nul",
  """$cmake"" -S ""$PSScriptRoot"" -B ""$build"" -G Ninja -DCMAKE_MAKE_PROGRAM=""$ninja"" -DCMAKE_BUILD_TYPE=$Config -DCMAKE_RUNTIME_OUTPUT_DIRECTORY=""$target""",
  """$cmake"" --build ""$build"" --parallel 4"
)
if(!$UseCMake) {
  # Build the engine with MSVC directly. The shared codec project still uses CMake and Ninja.
  New-Item -ItemType Directory -Force -Path "$target" | Out-Null
  $opt=if ($Config -eq 'Debug') {'/Od /MTd /Z7'} else {'/O2 /MT'}
  $debug=if ($Config -eq 'Debug') {'/DEBUG'} else {'/DEBUG:NONE'}
  $cl="cl /nologo /std:c++20 /utf-8 /EHsc /permissive- $opt /W4 /wd4324 /fp:precise /DNOMINMAX /DWIN32_LEAN_AND_MEAN /DUNICODE /D_UNICODE /D_WIN32_WINNT=0x0A00 /I..\.."
  $commands=@("call ""$vc"" >nul","cd /d ""$target""",
       "$cl /c ..\..\Mixer.cpp ..\..\Streaming.cpp",
       "$cl Mixer.obj Streaming.obj ..\..\tests\MixerTests.cpp /Fe:RelayTests.exe /link $debug /OPT:REF /OPT:ICF")
  if(Test-Path "$PSScriptRoot\main.cpp") {
      $commands+="$cl /DRELAY_STANDALONE=1 Mixer.obj Streaming.obj ..\..\Vm.cpp ..\..\main.cpp ..\..\Commands.cpp ..\..\standalone\Standalone.cpp /Fe:RelayEngine.exe /link $debug /OPT:REF /OPT:ICF advapi32.lib ole32.lib uuid.lib avrt.lib propsys.lib wtsapi32.lib user32.lib"
  }
  if(Test-Path "$PSScriptRoot\dsp\worker.cpp") { $commands+="$cl ..\..\dsp\worker.cpp /Fe:RelayNeural.exe" }
  if(Test-Path "$PSScriptRoot\codec\Decode.cpp") {
    $codecBuild=(Join-Path $PSScriptRoot "out\codec-$Config").Replace('\','/')
    $codecType=if($Config -eq 'Debug'){'Debug'}else{'Release'}
    $commands+="""$cmake"" -S ""$PSScriptRoot\codec"" -B ""$codecBuild"" -G Ninja -DCMAKE_MAKE_PROGRAM=""$ninja"" -DCMAKE_BUILD_TYPE=$codecType -DCMAKE_RUNTIME_OUTPUT_DIRECTORY=""$target"""
    $commands+="""$cmake"" --build ""$codecBuild"" --target RelayCodec --parallel 4"
  }
  if(Test-Path "$PSScriptRoot\codec\AppCapture.cpp") { $commands+="$cl ..\..\codec\AppCapture.cpp /Fe:RelayCapture.exe" }
  if(Test-Path "$PSScriptRoot\stems\main.cpp") { $commands+="$cl ..\..\stems\main.cpp /Fe:RelayStems.exe /link windowsapp.lib" }
  if(Test-Path "$PSScriptRoot\codec\RouteCheck.cpp") { $commands+="$cl ..\..\codec\RouteCheck.cpp /Fe:RelayRouteCheck.exe" }
  if(Test-Path "$PSScriptRoot\receiver\Receiver.cpp") { $commands+="$cl ..\..\receiver\Receiver.cpp /Fe:RelayReceiver.exe" }
}
& $env:ComSpec /d /s /c ($commands -join ' && ')
if ($LASTEXITCODE) {throw "Relay native build failed $LASTEXITCODE"}
if (!$SkipTest) {
  & "$target\RelayTests.exe" 1
  if ($LASTEXITCODE) {throw "Relay mixer test failed $LASTEXITCODE"}
}
