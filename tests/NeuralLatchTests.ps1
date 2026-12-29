[CmdletBinding()]
param([switch]$CompileOnly,[switch]$SkipNative)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$dest=Join-Path $root 'build\neural-latch'
New-Item -ItemType Directory -Force -Path $dest | Out-Null
$vswhere=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs=& $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if(!$vs){throw 'MSVC x64 and Roslyn are required'}
$compiler=Join-Path $vs 'MSBuild\Current\Bin\Roslyn\csc.exe'
if(!$SkipNative){
    $vc=Join-Path $vs 'VC\Auxiliary\Build\vcvars64.bat'
    $cl='cl /nologo /std:c++20 /utf-8 /EHsc /permissive- /O2 /MT /W4 /wd4324 /fp:precise /DNOMINMAX /DWIN32_LEAN_AND_MEAN /DUNICODE /D_UNICODE /D_WIN32_WINNT=0x0A00 /I..\..\native'
    $commands=@("call ""$vc"" >nul","cd /d ""$dest""",
        "$cl /DRELAY_STANDALONE=1 ..\..\native\Mixer.cpp ..\..\native\Streaming.cpp ..\..\native\Vm.cpp ..\..\native\main.cpp ..\..\native\Commands.cpp ..\..\native\standalone\Standalone.cpp /Fe:RelayEngine.exe /link /DEBUG:NONE /OPT:REF /OPT:ICF advapi32.lib ole32.lib uuid.lib avrt.lib propsys.lib wtsapi32.lib user32.lib",
        "$cl ..\..\tests\NeuralLatchWorker.cpp /Fe:RelayNeural.exe")
    & $env:ComSpec /d /s /c ($commands -join ' && ')
    if($LASTEXITCODE){throw 'Private native build failed'}
}
$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$libs='System','System.Core','System.Xml','System.Web.Extensions','System.Drawing','System.Windows.Forms','System.Xaml','System.IO.Compression','System.IO.Compression.FileSystem','Microsoft.CSharp','WPF\PresentationFramework','WPF\PresentationCore','WPF\WindowsBase','WPF\System.Speech'
$refs=$libs | ForEach-Object { "/r:$fx\$_.dll" }
$src=Get-ChildItem "$root\desktop" -Recurse -File -Filter '*.cs' | Sort-Object FullName | Select-Object -ExpandProperty FullName
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.NeuralLatchTests "/out:$dest\NeuralLatchTests.exe" $refs $src "$root\tests\NeuralLatchTests.cs"
if($LASTEXITCODE){throw 'Neural latch test compile failed'}
if(!$CompileOnly){
    # A unique executable path identifies the one expendable worker of this simulation.
    $run=Join-Path $dest ('fixture-'+[Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $run | Out-Null
    foreach($name in 'NeuralLatchTests.exe','RelayEngine.exe','RelayNeural.exe'){
        Copy-Item -LiteralPath (Join-Path $dest $name) -Destination $run
    }
    & "$run\NeuralLatchTests.exe" | Tee-Object -FilePath "$dest\result.txt"
    if($LASTEXITCODE){throw 'Neural latch regression failed'}
}
