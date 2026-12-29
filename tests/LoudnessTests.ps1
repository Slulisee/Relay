[CmdletBinding()]
param([switch]$CompileOnly,[switch]$RequireFFmpeg,[switch]$OfflineOnly)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$dest=Join-Path $root 'build\loudness'
New-Item -ItemType Directory -Force -Path $dest | Out-Null
$vswhere=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs=& $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild -property installationPath
if(!$vs){throw 'MSBuild with Roslyn not found'}
$compiler=Join-Path $vs 'MSBuild\Current\Bin\Roslyn\csc.exe'
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.LoudnessTests "/out:$dest\LoudnessTests.exe" "$root\desktop\Levels\Loudness.cs" "$root\tests\LoudnessTests.cs"
if($LASTEXITCODE){throw 'Loudness test compile failed'}
if(!$CompileOnly){
    $argsList=@()
    if(!$OfflineOnly){
        $ff=Get-Command -Name ffmpeg.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
        if($ff){$argsList+=@($ff.Source)}
    }
    if(!$argsList.Count -and $RequireFFmpeg){throw 'FFmpeg with ebur128 is required for this test'}
    & "$dest\LoudnessTests.exe" @argsList | Tee-Object -FilePath "$dest\loudness-test.txt"
    if($LASTEXITCODE){throw 'Loudness test failed'}
}
