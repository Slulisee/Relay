[CmdletBinding()]
param([switch]$CompileOnly,[string]$OutDir='build\importChecks')
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir $OutDir
if(!(Test-Path -LiteralPath (Join-Path $dest 'RelayCodec.exe'))){throw 'Build native\build.ps1 before running import tests.'}
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.ImportReportTests "/out:$dest\ImportReportTests.exe" $refs $src "$root\tests\ImportReportTests.cs"
if($LASTEXITCODE){throw 'Import report test compile failed'}
if(!$CompileOnly){
  & "$dest\ImportReportTests.exe"
  if($LASTEXITCODE){throw 'Import report tests failed'}
}
