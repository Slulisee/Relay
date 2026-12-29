[CmdletBinding()]
param([switch]$InstallTools)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$moduleRoot=Join-Path $root 'build\deck-cli'
$cli=Join-Path $moduleRoot 'node_modules\.bin\streamdeck.cmd'
$manifest=Join-Path $moduleRoot 'node_modules\@elgato\cli\package.json'
$plugin=Join-Path $root 'streamdeck\io.relay.audio.sdPlugin'
$dest=Join-Path $root 'dist'
$version='1.10.8'
if($InstallTools){
    & npm.cmd install "@elgato/cli@$version" --prefix $moduleRoot --ignore-scripts --no-fund --no-audit --cache "$root\build\deck-cli-cache"
    if($LASTEXITCODE){throw 'Stream Deck CLI installation failed'}
}
if(!(Test-Path -LiteralPath $cli) -or (Get-Content -LiteralPath $manifest -Raw|ConvertFrom-Json).version -ne $version){
    throw "Run tools\Pack-StreamDeck.ps1 -InstallTools to install Elgato CLI $version under build\deck-cli."
}
& node --test "$root\streamdeck\test.cjs"
if($LASTEXITCODE){throw 'Relay key tests failed'}
& $cli validate $plugin --no-update-check
if($LASTEXITCODE){throw 'Stream Deck validation failed'}
& $cli pack $plugin --no-update-check --output $moduleRoot --force
if($LASTEXITCODE){throw 'Stream Deck packaging failed'}
New-Item -ItemType Directory -Force -Path $dest | Out-Null
$out=Join-Path $dest 'Relay.streamDeckPlugin'
Copy-Item -LiteralPath "$moduleRoot\io.relay.audio.streamDeckPlugin" -Destination $out -Force
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive=[IO.Compression.ZipFile]::OpenRead($out)
try{
    $files=@('manifest.json','plugin.js','settings.html','settings.js')
    foreach($icon in @('control','on','off','relay')){
        $ext=if($icon -eq 'relay'){'png'}else{'svg'}
        $files+="icons/$icon.$ext"
        $files+="icons/$icon@2x.$ext"
    }
    if($archive.Entries.Count -ne $files.Length){throw 'Unexpected file count in package'}
    foreach($name in $files){
        $entry=$archive.GetEntry("io.relay.audio.sdPlugin/$name")
        if(!$entry){ throw "Package missing $name" }
        $stream=$entry.Open()
        try{
            $hash=(Get-FileHash -InputStream $stream -Algorithm SHA256).Hash
            if($hash -ne (Get-FileHash -LiteralPath "$plugin\$name" -Algorithm SHA256).Hash){
                throw "Package mismatch for $name"
            }
        }finally{$stream.Dispose()}
    }
    Write-Output "PASS $($archive.Entries.Count) verified plugin files"
}finally{$archive.Dispose()}
Write-Output "$((Get-FileHash -LiteralPath $out -Algorithm SHA256).Hash.ToLowerInvariant())  Relay.streamDeckPlugin"
