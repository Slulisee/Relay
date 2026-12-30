[CmdletBinding()]
param(
    [string]$OutDir='build\worker-stall',
    [string]$NativeRoot='native',
    [string]$Engine,
    [switch]$CompileOnly
)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$native=[IO.Path]::GetFullPath([IO.Path]::Combine($root,$NativeRoot))
$dest=[IO.Path]::GetFullPath([IO.Path]::Combine($root,$OutDir))
New-Item -ItemType Directory -Force -Path $dest | Out-Null
$finder=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs=& $finder -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if(!$vs){throw 'Visual C++ x64 compiler required'}
$vc=Join-Path $vs 'VC\Auxiliary\Build\vcvars64.bat'
$cl='cl /nologo /std:c++20 /utf-8 /EHsc /permissive- /O2 /MT /W4 /wd4324 /fp:precise /DNOMINMAX /DWIN32_LEAN_AND_MEAN /DUNICODE /D_UNICODE /D_WIN32_WINNT=0x0A00'
$commands=@("call ""$vc"" >nul","cd /d ""$dest""")
if(!$Engine){
    $Engine=Join-Path $dest 'RelayEngine.exe'
    $commands+="$cl /DRELAY_STANDALONE=1 /I""$native"" ""$native\Mixer.cpp"" ""$native\Streaming.cpp"" ""$native\Vm.cpp"" ""$native\main.cpp"" ""$native\Commands.cpp"" ""$native\standalone\Standalone.cpp"" /Fe:RelayEngine.exe /link /DEBUG:NONE /OPT:REF /OPT:ICF advapi32.lib ole32.lib uuid.lib avrt.lib propsys.lib wtsapi32.lib user32.lib"
}else{
    $Engine=[IO.Path]::GetFullPath([IO.Path]::Combine($root,$Engine))
    if(!(Test-Path -LiteralPath $Engine -PathType Leaf)){throw 'Build RelayEngine first'}
}
$commands+="$cl /I""$native"" ""$PSScriptRoot\WorkerStall.cpp"" /Fe:RelayNeural.exe /link /DEBUG:NONE /OPT:REF /OPT:ICF"
& $env:ComSpec /d /s /c ($commands -join ' && ')
if($LASTEXITCODE){throw 'Worker stall test build failed'}
if($CompileOnly){return}
$account=[Security.Principal.WindowsIdentity]::GetCurrent().User.Value
& python -X utf8 "$PSScriptRoot\WorkerStall.py" $account $Engine "$dest\RelayNeural.exe" | Tee-Object -FilePath "$dest\result.txt"
if($LASTEXITCODE){throw "Worker stall tests failed. See $dest\result.txt"}
