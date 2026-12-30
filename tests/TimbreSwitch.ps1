[CmdletBinding()]
param([ValidateSet("Release","Test","Debug","RelWithDebInfo")][string]$NativeConfig='Release',
      [string]$OutDir='build',[switch]$CompileOnly,[switch]$RebuildWorker)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
# Never replace a production engine. The marker is compiled only into this dedicated test folder.
$dest=[IO.Path]::GetFullPath([IO.Path]::Combine($root,$OutDir,'TimbreSwitch'))
New-Item $dest -ItemType Directory -Force | Out-Null
$vswhere=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs=& $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if(!$vs){throw 'Visual Studio C++ Build Tools required'}
if(!$RebuildWorker){
    $worker=Join-Path $root "native\out\$NativeConfig\RelayNeural.exe"
    if(!(Test-Path -LiteralPath $worker)){throw 'Build RelayNeural first or use -RebuildWorker'}
    Copy-Item -LiteralPath $worker -Destination $dest -Force
}
$vc=Join-Path $vs 'VC\Auxiliary\Build\vcvars64.bat'
$cl='cl /nologo /std:c++20 /utf-8 /EHsc /permissive- /O2 /MT /W4 /wd4324 /fp:precise /DNOMINMAX /DWIN32_LEAN_AND_MEAN /DUNICODE /D_UNICODE /D_WIN32_WINNT=0x0A00'
$files='Vm','main','Commands','Mixer','Streaming','standalone\Standalone' | ForEach-Object {'"'+$root+'\native\'+$_+'.cpp"'}
$command="call ""$vc"" >nul && $cl /DRELAY_STANDALONE=1 /DRELAY_TIMBRE_FIXTURE=1 /I""$root\native"" $($files -join ' ') /Fe:RelayEngine.exe /link /DEBUG:NONE /OPT:REF /OPT:ICF advapi32.lib ole32.lib uuid.lib avrt.lib propsys.lib wtsapi32.lib user32.lib"
if($RebuildWorker){
    # Keep both binaries on matching source even before the next release build.
    $command+=" && $cl ""$root\native\dsp\worker.cpp"" /Fe:RelayNeural.exe /link /DEBUG:NONE /OPT:REF /OPT:ICF"
}
Push-Location $dest
try {
    & $env:ComSpec /d /s /c $command
    if($LASTEXITCODE){throw 'Timbre marker engine compile failed'}
}finally{Pop-Location}
$compiler=Join-Path $vs 'MSBuild\Current\Bin\Roslyn\csc.exe'
$fx=Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319'
$libs='System','System.Core','System.Xml','System.Web.Extensions','System.Drawing','System.Windows.Forms','System.Xaml','System.IO.Compression','System.IO.Compression.FileSystem','Microsoft.CSharp','WPF\PresentationFramework','WPF\PresentationCore','WPF\WindowsBase','WPF\System.Speech'
$refs=$libs | ForEach-Object { "/r:$fx\$_.dll" }
$src=Get-ChildItem "$root\desktop" -Recurse -File -Filter '*.cs' | Sort-Object FullName | Select-Object -ExpandProperty FullName
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.TimbreSwitch "/out:$dest\TimbreSwitch.exe" $refs $src "$root\tests\TimbreSwitch.cs"
if($LASTEXITCODE){throw 'Timbre switch harness compile failed'}
if(!$CompileOnly){
    & "$dest\TimbreSwitch.exe" | Tee-Object "$dest\TimbreSwitch.txt"
    if($LASTEXITCODE){throw 'Timbre switch regression failed'}
}
