[CmdletBinding()]
param([ValidatePattern('^[a-zA-Z0-9_-]+$')][string]$NativeConfig='Release')
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\scene-audition-tests'
foreach($name in 'RelayEngine.exe','RelayNeural.exe'){
    $binary=Join-Path $root "native\out\$NativeConfig\$name"
    if(!(Test-Path -LiteralPath $binary)){throw "Build the native $NativeConfig binaries first."}
    Copy-Item -LiteralPath $binary -Destination $dest -Force
}
& python "$root\tests\SceneAuditionTests.py" "$dest\RelayEngine.exe"
if($LASTEXITCODE){throw 'Scene audio checks failed'}
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.SceneAuditionTests "/out:$dest\SceneAuditionTests.exe" $refs $src "$root\tests\SceneAuditionTests.cs"
if($LASTEXITCODE){throw 'Scene audition compilation failed'}
& "$dest\SceneAuditionTests.exe" | Tee-Object -FilePath "$dest\results.txt"
if($LASTEXITCODE){throw 'Scene audition failed'}
