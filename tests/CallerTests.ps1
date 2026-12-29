[CmdletBinding()]
param([switch]$CompileOnly,[switch]$RequireOpus)
$ErrorActionPreference='Stop'
# Reuse the app's compiler, framework references and freshly staged binaries.
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly -OutDir 'build\caller'
foreach($component in 'RelayEngine.exe','RelayNeural.exe'){
  if(!(Test-Path -LiteralPath (Join-Path $dest $component))){throw 'Build native\build.ps1 before running caller tests.'}
}
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.CallerTests "/out:$dest\CallerTests.exe" $refs $src "$root\tests\CallerTests.cs"
if($LASTEXITCODE){throw 'Caller test compile failed'}
if(!$CompileOnly){
  $flags=@()
  if($RequireOpus){$flags+='--require-opus'}
  & "$dest\CallerTests.exe" @flags
  if($LASTEXITCODE){throw 'Caller tests failed'}
}
