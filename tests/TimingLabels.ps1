[CmdletBinding()]
param([string]$CsvPath)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
if(!$CsvPath){$CsvPath=Join-Path $root 'native\out\Test\VoiceTiming\profiles.csv'}
if(!(Test-Path -LiteralPath $CsvPath)){throw 'Run native\tests\VoiceTiming.ps1 first.'}
$profiles=Import-Csv -LiteralPath $CsvPath
$source=Get-Content -LiteralPath (Join-Path $root 'desktop\UI\SettingsPanels.cs') -Raw
if($source -notmatch 'DefaultOnsets=\{([^}]+)\}'){throw 'Missing picker timing data'}
$frames=$Matches[1].Split(',')
if($profiles.Count -ne 21 -or $frames.Count -ne 21){throw 'Expected Clean and 20 DSP voices'}
for($id=0;$id -lt 21;$id++){
    $entry=$profiles[$id]
    if([int]$entry.id -ne $id -or $entry.rate -ne '48000' -or $entry.frames -ne '512' -or $entry.pads -ne '16' -or $entry.trialsPerCondition -ne '128'){throw "Unexpected profile shape at $id"}
    $max=[Math]::Max([int]$entry.quietP95Frames,[int]$entry.backgroundP95Frames)
    if($max -ne [int]$frames[$id] -or $max -ne [int]$entry.onsetP95Frames){throw "Stale onset label for $($entry.name)"}
    if($entry.padDelayFrames -ne '0'){throw "Delayed pad on $($entry.name)"}
}
Write-Output 'PASS all 21 onset labels match the larger measured p95. No unrelated pad delay.'
