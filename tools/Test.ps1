[CmdletBinding()]
param([switch]$SkipBuild,[switch]$Extensions)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
if(!$SkipBuild){& "$PSScriptRoot\Build.ps1" -Harness}
$hostId=[Security.Principal.WindowsIdentity]::GetCurrent().User.Value
& "$root\build\Relay\Integration.exe"
if($LASTEXITCODE){throw 'Controller integration failed'}
& python "$root\tests\B1Levels.py"
if($LASTEXITCODE){throw 'B1 synthetic detector tests failed'}
& python "$root\native\tests\Smoke.py" $hostId
if($LASTEXITCODE){throw 'Native transport smoke failed'}
& "$root\tests\Test-DesktopUI.ps1" -WithScenes
& "$root\tests\CallerTests.ps1" -RequireOpus
& python "$root\tests\CodecImportTests.py" "$root\build\Relay\RelayCodec.exe"
if($LASTEXITCODE){throw 'File decoder checks failed'}
& "$root\tests\DiscoverTests.ps1"
& "$root\tests\AssistedTests.ps1"
& "$root\tests\LibraryTests.ps1"
& "$root\tests\RelinkTests.ps1"
& "$root\tests\ImportReportTests.ps1"
& "$root\tests\ShareTests.ps1"
& "$root\tests\ProfileWorkTests.ps1"
& "$root\tests\SceneEndTests.ps1"
& "$root\tests\SceneStress.ps1"
& "$root\tests\SceneActionTests.ps1"
& "$root\tests\SceneRampTests.ps1"
& "$root\tests\SceneClockTests.ps1"
& "$root\tests\EmergencyTests.ps1"
& "$root\tests\PadIdentityTests.ps1"
& "$root\tests\PadRevisionTests.ps1" -NativeConfig Release
& python "$root\native\tests\CutBarrier.py" "$root\build\Relay\RelayEngine.exe" $hostId
if($LASTEXITCODE){throw 'Emergency control protocol failed'}
& python "$root\native\tests\OwnerWatch.py" "$root\build\Relay\RelayEngine.exe" $hostId
if($LASTEXITCODE){throw 'Desktop owner recovery failed'}
& "$root\tests\EngineLifetimeTests.ps1" -Config Release -UseBuiltEngine
& "$root\tests\RecoveryUiTests.ps1" -NativeConfig Release
& python "$root\native\tests\ClockProtocol.py" "$root\build\Relay\RelayEngine.exe" $hostId
if($LASTEXITCODE){throw 'Audio clock protocol failed'}
& "$root\tests\SceneSpeechTests.ps1"
& "$root\tests\SearchMatchTests.ps1"
& "$root\tests\MediaPrefixTests.ps1"
& "$root\tests\SceneAuditionTests.ps1"
& "$root\tests\QuickCompareTests.ps1"
& "$root\tests\GestureTests.ps1"
& "$root\tests\PotatoTests.ps1"
& "$root\native\tests\MutedStrip.ps1"
& "$root\tests\StripRouteTests.ps1"
& "$root\tests\SignalTests.ps1"
& python "$root\native\tests\MixTake.py" $hostId --exe "$root\native\out\Release\RelayEngine.exe"
if($LASTEXITCODE){throw 'Mix snapshot tests failed'}
& "$root\native\tests\MixExport.ps1"
& "$root\tests\ReceiverTests.ps1" -Binary "$root\native\out\Release\RelayReceiver.exe"
& "$root\tests\MixReviewTests.ps1"
& "$root\tests\CaptureReviewTests.ps1" -NativeConfig Release
& "$root\native\tests\AppReplay.ps1"
& "$root\tests\AppReplayTests.ps1" -NativeConfig Release
& "$root\tests\PhraseTests.ps1" -NativeConfig Release
& "$root\tests\LoudnessTests.ps1"
& "$root\tests\MatchingTests.ps1"
& "$root\tests\CancellationTests.ps1"
& "$root\tests\VoiceHoldTests.ps1"
& "$root\tests\TalkTimingTests.ps1"
& "$root\tests\PadHoldTests.ps1"
& "$root\tests\LateCueTests.ps1" -NativeConfig Release
& "$root\tests\CueOwnershipTests.ps1" -NativeConfig Release
& "$root\tests\SetupWindowTests.ps1"
& "$root\tests\ReadyPadTests.ps1"
& "$root\tests\KeepReadyTests.ps1"
& "$root\tests\ListeningTests.ps1"
& "$root\tests\StemTests.ps1"
& "$root\tests\RackTests.ps1"
& "$root\tests\ClipStudioTests.ps1"
& "$root\tests\TransportTests.ps1" -Config Release
& "$root\tests\PriorityTests.ps1" -Config Release
& "$root\tests\StorageFaultTests.ps1"
& "$root\tests\InputCalibrationTests.ps1"
& "$root\tests\SoundcheckTests.ps1"
& "$root\tests\SpeechLevelTests.ps1"
& "$root\tests\SetlistTests.ps1"
& "$root\tests\BoardActionsTests.ps1"
& "$root\tests\PadPlaybackTests.ps1" -Config Release
& "$root\tests\RouteCheckTests.ps1" -Config Release
& "$root\tests\VoiceLabTests.ps1"
& "$root\tests\TimbreLibraryTests.ps1"
& "$root\tests\TimbreUiTests.ps1"
& "$root\native\tests\WorkerWake.ps1"
& "$root\tests\WorkerStall.ps1" -Engine "$root\native\out\Release\RelayEngine.exe"
& "$root\tests\NeuralLatchTests.ps1"
if($Extensions){
    & "$root\tests\AccessLayoutTests.ps1"
    & "$root\tests\ObsTests.ps1"
    & "$root\tests\RemoteTests.ps1" -RequireWeb
    & "$root\tests\PhoneTests.ps1"
    & "$root\tests\VstTests.ps1"
    & node --test "$root\streamdeck\test.cjs"
    if($LASTEXITCODE){throw 'Stream Deck checks failed'}
}
Write-Output 'PASS requested offline suites. No hardware sends requested.'
