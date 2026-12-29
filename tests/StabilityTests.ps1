[CmdletBinding()]
param([ValidateRange(10,28800)][int]$Seconds=300,[switch]$EightHours,[switch]$Build)
$ErrorActionPreference='Stop'
if($EightHours){$Seconds=28800}
$out='build\stability-'+(Get-Date -Format 'yyyyMMdd-HHmmss')+'-'+[guid]::NewGuid().ToString('N').Substring(0,8)
. (Join-Path $PSScriptRoot '..\tools\Build.ps1') -DesktopOnly:(!$Build) -OutDir $out
if(!(Test-Path -LiteralPath "$dest\RelayEngine.exe")){throw 'Build the engine first or add -Build'}
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 /utf8output /codepage:65001 /optimize+ /deterministic /main:Relay.StabilityTests "/out:$dest\Stability.exe" $refs $src "$root\tests\StabilityTests.cs"
if($LASTEXITCODE){throw 'Stability test compilation failed'}
Write-Output "Running for $Seconds seconds. Live logs in $dest"
$cases=@()
try {
    foreach($name in 'idle','active'){
        $test=Start-Process -FilePath "$dest\Stability.exe" -WindowStyle Hidden -ArgumentList "$name $Seconds" -PassThru -RedirectStandardOutput "$dest\$name.txt" -RedirectStandardError "$dest\$name.err"
        $cases+=[pscustomobject]@{App=$test;Name=$name}
    }
    $timer=[Diagnostics.Stopwatch]::StartNew()
    while($cases.App.HasExited -contains $false){
        if($timer.Elapsed.TotalSeconds -gt $Seconds+90){throw 'Stability test timed out'}
        foreach($case in $cases){
            if($case.App.HasExited -and $case.App.ExitCode -ne 0){
                Get-Content "$dest\$($case.Name).txt","$dest\$($case.Name).err"
                throw "$($case.Name) failed"
            }
        }
        Start-Sleep -Seconds 1
    }
    foreach($case in $cases){
        $case.App.WaitForExit()
        Get-Content "$dest\$($case.Name).txt","$dest\$($case.Name).err"
        if($case.App.ExitCode -ne 0){throw "$($case.Name) failed"}
    }
} finally {
    foreach($case in $cases){
        if(!$case.App.HasExited -and $case.App.Path -eq "$dest\Stability.exe"){$case.App.Kill()}
        $case.App.Dispose()
    }
}
