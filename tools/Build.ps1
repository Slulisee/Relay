[CmdletBinding()]
param([switch]$DesktopOnly,[switch]$SkipTest,[switch]$Harness,[string]$OutDir='build\Relay')
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$vswhere=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs=& $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (!$vs) {throw 'Install Visual Studio 2022 Build Tools with Desktop development with C++ and MSBuild.'}
$compiler=Join-Path $vs 'MSBuild\Current\Bin\Roslyn\csc.exe'
$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$dest=[IO.Path]::GetFullPath([IO.Path]::Combine($root,$OutDir))
New-Item -ItemType Directory -Force -Path $dest | Out-Null
if(!$DesktopOnly){& "$root\native\build.ps1" -SkipTest:$SkipTest}
$components='RelayEngine','RelayCodec','RelayCapture','RelayNeural','RelayRouteCheck','RelayStems','RelayReceiver'
foreach($component in $components){
  $file="$root\native\out\Release\$component.exe"
  if(Test-Path -LiteralPath $file){Copy-Item -LiteralPath $file -Destination $dest -Force}
  elseif(!$DesktopOnly){throw "Missing $component binary"}
}
& "$PSScriptRoot\Icon.ps1" -Folder $dest
$libs='System','System.Core','System.Xml','System.Web.Extensions','System.Drawing','System.Windows.Forms','System.Xaml','System.IO.Compression','System.IO.Compression.FileSystem','Microsoft.CSharp','WPF\PresentationFramework','WPF\PresentationCore','WPF\WindowsBase','WPF\System.Speech'
$refs=$libs | ForEach-Object { "/r:$fx\$_.dll" }
$src=Get-ChildItem "$root\desktop" -Recurse -File -Filter '*.cs' | Sort-Object FullName | Select-Object -ExpandProperty FullName
& $compiler /nologo /target:winexe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.Program "/win32icon:$dest\Relay.ico" "/out:$dest\Relay.exe" $refs $src
if($LASTEXITCODE){throw 'Desktop build failed'}
if($Harness){
  & $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.Integration "/out:$dest\Integration.exe" $refs $src "$root\tests\Integration.cs"
  if($LASTEXITCODE){throw 'Integration test build failed'}
}
foreach($doc in 'LICENSE','README.md','NOTICE.md'){
    if(Test-Path -LiteralPath "$root\$doc"){Copy-Item -LiteralPath "$root\$doc" -Destination $dest -Force}
}
# Keep the offline manual within the installer's existing allowlist. Only public guides go in.
$chapters='Handbook','Start-DE','Start-FR','Start-ES','RouteCheck','Signal','SpeechLevel','Matching','Loudness','VoiceTiming','Listening','Stems','PadMix','ClipStudio','Transport','Library','Voices','Rack','Caller','Receiver','Speech','Discover','Controllers','Scenes','Setlists','Obs','Remote','Vst'
$manual=foreach($chapter in $chapters){
    $path=Join-Path $root "docs\$chapter.md"
    if(Test-Path -LiteralPath $path){
        $body=[IO.File]::ReadAllText($path).Trim()
        $body=$body -replace '\]\(\.\./','](https://github.com/Slulisee/Relay/blob/v0.10.0/'
        $body=$body -replace '\]\((?=images/)','](https://github.com/Slulisee/Relay/blob/v0.10.0/docs/'
        $body=$body -replace '\]\((?=[A-Za-z0-9-]+\.md)','](https://github.com/Slulisee/Relay/blob/v0.10.0/docs/'
        $body
    }elseif(!$DesktopOnly){throw "Missing offline chapter $chapter"}
}
[IO.File]::WriteAllText((Join-Path $dest 'Handbook.md'),($manual -join "`n`n---`n`n"),[Text.UTF8Encoding]::new($false))
Write-Output "Built $dest\Relay.exe"
