[CmdletBinding()]
param([string]$OutDir='build\Relay',[switch]$Fixture)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$vswhere=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs=& $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if(!$vs){throw 'Install Visual Studio 2022 Build Tools with Desktop development with C++.'}
$vc=Join-Path $vs 'VC\Auxiliary\Build\vcvars64.bat'
$dest=[IO.Path]::GetFullPath([IO.Path]::Combine($root,$OutDir))
$output="$root\build\vst"
$id='4f547e8e102b47de4a8b8aaf343c73b700786372'
$digest='6C7EE5E567E9C84F22A5BD037BBD58E3DC922E985E4AB27B583E7DACAEF51409'
$archive="$output\api.zip"
New-Item -ItemType Directory -Force -Path $output,$dest | Out-Null
if(!(Test-Path -LiteralPath $archive)){
    $tmp="$output\$id.download"
    Invoke-WebRequest "https://codeload.github.com/steinbergmedia/vst3_pluginterfaces/zip/$id" -OutFile $tmp -UseBasicParsing
    if((Get-FileHash $tmp -Algorithm SHA256).Hash -ne $digest){throw 'Steinberg header source mismatch'}
    Move-Item -LiteralPath $tmp -Destination $archive
}
if((Get-FileHash $archive -Algorithm SHA256).Hash -ne $digest){throw 'Steinberg header cache mismatch'}
# Expand only the verified interface headers. Never link an SDK binary.
Add-Type -AssemblyName System.IO.Compression.FileSystem
$package=[IO.Compression.ZipFile]::OpenRead($archive)
try{
    $prefix="vst3_pluginterfaces-$id/"
    foreach($part in $package.Entries){
        if(!$part.FullName.StartsWith($prefix) -or !$part.FullName.EndsWith('.h')){continue}
        $path=Join-Path "$output\pluginterfaces" $part.FullName.Substring($prefix.Length)
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $path) | Out-Null
        [IO.Compression.ZipFileExtensions]::ExtractToFile($part,$path,$true)
    }
}finally{$package.Dispose()}
$cl='cl /nologo /std:c++20 /utf-8 /EHsc /permissive- /MT /O2 /W4 /wd4191 /DNOMINMAX /DWIN32_LEAN_AND_MEAN /DUNICODE /D_UNICODE /I.'
$commands=@(
    "call ""$vc"" >nul",
    "cd /d ""$output""",
    "$cl ""$root\native\vst\Render.cpp"" /Fe:RelayVst.exe /link ole32.lib /DYNAMICBASE /NXCOMPAT"
)
if($Fixture){
    $commands+="$cl /LD ""$root\tests\VstFixture.cpp"" /Fe:Fixture.vst3"
}
& $env:ComSpec /d /s /c ($commands -join ' && ')
if($LASTEXITCODE){throw 'VST3 worker build failed'}
Copy-Item -LiteralPath "$output\RelayVst.exe" -Destination $dest -Force
Copy-Item -LiteralPath "$root\native\vst\LICENSE-Steinberg.txt" -Destination $dest -Force
Write-Output "Built $dest\RelayVst.exe"
