[CmdletBinding()]
param([switch]$Load)
$ErrorActionPreference='Stop'
$src=(Resolve-Path -LiteralPath "$PSScriptRoot\..").Path
$out=Join-Path ([System.IO.Path]::GetTempPath()) ('Relay-WorkerWake-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $out | Out-Null
$finder=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs=& $finder -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if(!$vs){throw 'Visual C++ x64 compiler required'}
$vc=Join-Path $vs 'VC\Auxiliary\Build\vcvars64.bat'
$cl='cl /nologo /std:c++20 /utf-8 /EHsc /permissive- /O2 /MT /W4 /wd4324 /fp:precise /DNOMINMAX /DWIN32_LEAN_AND_MEAN /DUNICODE /D_UNICODE /D_WIN32_WINNT=0x0A00'
$build=@(
    "call ""$vc"" >nul",
    "cd /d ""$out""",
    "$cl /I""$src"" ""$PSScriptRoot\WorkerWake.cpp"" /Fe:WorkerWake.exe /link /DEBUG:NONE /OPT:REF /OPT:ICF"
)
$previous=$env:RELAY_DATA
try{
    & $env:ComSpec /d /s /c ($build -join ' && ')
    if($LASTEXITCODE){throw 'Worker wake test build failed'}
    Copy-Item -LiteralPath "$out\WorkerWake.exe" -Destination "$out\RelayNeural.exe"
    $env:RELAY_DATA=$out
    $flags=@()
    if($Load){$flags+='--load'}
    & "$out\WorkerWake.exe" @flags
    if($LASTEXITCODE){throw 'Worker wake test failed'}
}finally{
    $env:RELAY_DATA=$previous
    foreach($name in 'WorkerWake.obj','WorkerWake.exe','RelayNeural.exe'){
        $file=Join-Path $out $name
        if(Test-Path -LiteralPath $file){Remove-Item -LiteralPath $file -Force}
    }
    if(!(Get-ChildItem -LiteralPath $out -Force)){Remove-Item -LiteralPath $out}
}
