[CmdletBinding()]
param([string]$BrowserScript,[switch]$CompileOnly)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\phone-tests'
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.PhoneTests "/out:$dest\PhoneTests.exe" $refs $src "$root\tests\PhoneTests.cs"
if($LASTEXITCODE){throw 'Phone tests failed to compile'}
if(!$CompileOnly){
    if($BrowserScript){ & "$dest\PhoneTests.exe" (Get-Command node.exe).Source (Resolve-Path -LiteralPath $BrowserScript).Path }
    else{ & "$dest\PhoneTests.exe" }
    if($LASTEXITCODE){throw 'Phone tests failed'}
}
