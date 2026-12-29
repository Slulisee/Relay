[CmdletBinding()]
param([switch]$Offline,[switch]$CompileOnly,[ValidateSet('Release','RelWithDebInfo','Test')][string]$NativeConfig='Release')
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\quickcompare-tests'
if(!$Offline){
    $engine=Join-Path $root "native\out\$NativeConfig\RelayEngine.exe"
    if(!(Test-Path -LiteralPath $engine)){throw "Build native\build.ps1 -Config $NativeConfig first."}
    Copy-Item -LiteralPath $engine -Destination $dest -Force
}
$testRefs=$refs+@("/r:$fx\WPF\UIAutomationTypes.dll","/r:$fx\WPF\UIAutomationProvider.dll")
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.QuickCompareTests "/out:$dest\QuickCompareTests.exe" $testRefs $src "$root\tests\QuickCompareTests.cs"
if($LASTEXITCODE){throw 'Quick editor tests failed to compile.'}
if(!$CompileOnly){
    $flags=@()
    if($Offline){$flags+='--offline'}
    & "$dest\QuickCompareTests.exe" @flags
    if($LASTEXITCODE){throw "Quick editor tests failed. See $dest\results.txt."}
}
