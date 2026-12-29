[CmdletBinding()]
param(
    [switch]$Onnx,
    [switch]$DirectX
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$out=Join-Path $root 'build\voice'
$finder=Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs=& $finder -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (!$vs) {throw 'MSVC x64 C++ Build Tools not found'}
$vc=Join-Path $vs 'VC\Auxiliary\Build\vcvars64.bat'
New-Item -ItemType Directory -Force -Path $out | Out-Null
$cl="cl /nologo /O2 /MT /EHsc /std:c++20 /W4 /WX /utf-8 /permissive- /DUNICODE /D_UNICODE /DNOMINMAX /DWIN32_LEAN_AND_MEAN /D_WIN32_WINNT=0x0A00"
$targets=[ordered]@{'worker'='RelayNeural';'voice_test'='voice_test';'neural_test'='neural_test'}
if ($Onnx -or $DirectX) { $targets['color_check']='color_check' }
$commands=@("call ""$vc"" >nul","cd /d ""$out""")
foreach ($source in $targets.Keys) {
    $commands+="$cl /Fe:$($targets[$source]).exe ..\..\native\dsp\$source.cpp"
}
& $env:ComSpec /d /s /c ($commands -join ' && ')
if ($LASTEXITCODE) {throw "Voice test build failed $LASTEXITCODE"}
foreach ($name in @('voice_test','neural_test')) {
    & (Join-Path $out "$name.exe") | Tee-Object -FilePath (Join-Path $out "$name.txt")
    if ($LASTEXITCODE) {throw "$name failed $LASTEXITCODE"}
}
& python (Join-Path $PSScriptRoot 'profile_test.py') (Join-Path $out 'RelayNeural.exe') | Tee-Object -FilePath (Join-Path $out 'profile_test.txt')
if ($LASTEXITCODE) {throw "Profile tests failed $LASTEXITCODE"}
if ($Onnx -or $DirectX) {
    if (!(Test-Path -LiteralPath (Join-Path $PSScriptRoot 'colors.onnx'))) {
        & python (Join-Path $PSScriptRoot 'export_colors.py')
        if ($LASTEXITCODE) {throw "ONNX export failed $LASTEXITCODE"}
    }
    $flags=@()
    if ($DirectX) { $flags+='--directx' }
    & (Join-Path $out 'color_check.exe') (Join-Path $PSScriptRoot 'colors.onnx') @flags | Tee-Object -FilePath (Join-Path $out 'color_check.txt')
    if ($LASTEXITCODE) {throw "ONNX parity failed $LASTEXITCODE"}
}
