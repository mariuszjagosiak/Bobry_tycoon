# Runs all pure logic tests and compiles the game. Needs only the installed Unity editor.
#   powershell -ExecutionPolicy Bypass -File Tools\Tests\run.ps1
param([string]$UnityData = "C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Data")

$ErrorActionPreference = 'Stop'
$tests = $PSScriptRoot
$project = (Resolve-Path (Join-Path $tests '..\..')).Path
$game = Join-Path $project 'Assets\_Game'
$scripts = Join-Path $game 'Scripts'
$out = Join-Path ([IO.Path]::GetTempPath()) 'BeaverTownTests'
if (Test-Path $out) { Remove-Item -Recurse -Force $out }  # only the build output in the temp folder
New-Item -ItemType Directory -Force $out | Out-Null

$dotnet = Join-Path $UnityData 'DotNetSdk\dotnet.exe'
$csc = (Get-ChildItem (Join-Path $UnityData 'DotNetSdk\sdk') -Directory | Select-Object -First 1).FullName + '\Roslyn\bincore\csc.dll'
$netstandard = Join-Path $UnityData 'NetStandard\ref\2.1.0\netstandard.dll'
$env:DOTNET_ROOT = Join-Path $UnityData 'DotNetSdk'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$runtime = '{"runtimeOptions":{"tfm":"net10.0","framework":{"name":"Microsoft.NETCore.App","version":"8.0.0"},"rollForward":"LatestMajor"}}'

$script:total = 0
$script:failed = 0
$script:warnings = 0

function Invoke-Compile($name, $target, $sources, $refs, $defines) {
    $list = @($csc, '-nologo', '-nostdlib', '-langversion:9', '-warn:4', '-nullable:disable', "-target:$target", "-out:$out\$name")
    foreach ($d in $defines) { $list += "-define:$d" }
    $list += "-r:$netstandard"
    foreach ($r in $refs) { $list += "-r:$r" }
    $list += $sources
    $text = & $dotnet $list
    $script:warnings += @($text | Where-Object { $_ -match 'warning CS' }).Count
    if ($LASTEXITCODE -ne 0) { $text | Write-Output; throw "compile failed: $name" }
    $text | Where-Object { $_ -match 'warning CS' } | Write-Output
}

function Invoke-Tests($name, $sources, $arguments, $defines) {
    Invoke-Compile "$name.exe.dll" 'exe' $sources @() $defines
    Set-Content -Path "$out\$name.exe.runtimeconfig.json" -Value $runtime -Encoding ascii
    Copy-Item $netstandard $out -Force
    $text = & $dotnet (@('exec', "$out\$name.exe.dll") + $arguments)
    $code = $LASTEXITCODE
    $text | Where-Object { $_ -match '^FAIL|FAILED|Exception' } | Write-Output
    $summary = @($text | Where-Object { $_ -match 'ALL TESTS PASSED \((\d+) checks\)|(\d+) of (\d+) FAILED' }) | Select-Object -Last 1
    if ($summary -match 'ALL TESTS PASSED \((\d+) checks\)') { $count = [int]$Matches[1]; $bad = 0 }
    elseif ($summary -match '(\d+) of (\d+) FAILED') { $count = [int]$Matches[2]; $bad = [int]$Matches[1] }
    else { $count = 0; $bad = 1; Write-Output "no result from $name (exit code $code)" }
    $script:total += $count
    $script:failed += $bad
    Write-Output ("{0}: {1} checks, {2} failed" -f $name, $count, $bad)
}

# The pictures as raw bytes.
$data = "$out\data"
Invoke-Compile 'makedata.exe.dll' 'exe' @("$tests\MakeData.cs") @() @()
Set-Content -Path "$out\makedata.exe.runtimeconfig.json" -Value $runtime -Encoding ascii
Copy-Item $netstandard $out -Force
& $dotnet exec "$out\makedata.exe.dll" (Join-Path $game 'Resources\Art\Smooth') $data
if ($LASTEXITCODE -ne 0) { throw 'the pictures could not be read' }

$balance = Join-Path $game 'Data\GameBalance.asset'
$config = Join-Path $game 'Resources\WorldConfig.asset'

# 1) core: saves, trips, bridges, market, orders, world layout
$core = 'BridgeLogic BuildingLogic ResourceWallet TripLogic TripModel SaveData SaveCodec SaveFile MiniJson Village SaveSeal TrustedClock ConnectionGate RewardedAds AdLayout OrderModel OrderBoard XpLogic DevView ScenarioScript ScenarioRunner TaskSlotLogic MarketLogic ResourceSources DevGridMath ConstructionMath NumberFormatter TimeFormatter GameBalanceData WorldMapMath CameraPanLogic DustMath SpriteSheetMath EffectsMath SpriteCuts AnimalMath RiverBanks WorldOrder ForestMath UiMath Texts Navigation Readability BeaverPaths MountainMath ForesterLogic'.Split(' ')
$sources = @()
foreach ($f in $core) { $sources += "$scripts\$f.cs" }
# The tests need one resource that the game does not have (to check that new ones work).
$wallet = [IO.File]::ReadAllText("$scripts\ResourceWallet.cs")
if (-not $wallet.Contains('Carrots = 6 }')) { throw 'ResourceWallet.cs: the list of resources changed, update run.ps1' }
[IO.File]::WriteAllText("$out\ResourceWallet.cs", $wallet.Replace('Carrots = 6 }', 'Carrots = 6, TestResource = 7 }'))
$sources = @($sources | Where-Object { $_ -notlike '*\ResourceWallet.cs' }) + "$out\ResourceWallet.cs"
$sources += (Get-ChildItem "$tests\core\*.cs").FullName
$sources += "$tests\LifecycleStub.cs"
Invoke-Tests 'core' $sources @("$out\save", $balance, $data, $config) @('UNITY_ENABLE_CHECKS')

# 2) beaver pictures
Invoke-Tests 'beaver' @("$scripts\SpriteSheetMath.cs", "$scripts\BeaverFrames.cs", "$scripts\Navigation.cs", "$tests\beaver\Tests.cs") @($data) @()

# 3) newer tests: readability, market, dev checks, zoom, navigation
$newer = 'Readability SpriteSheetMath DevChecks ForestMath CameraPanLogic WorldMapMath RiverBanks ResourceWallet WorldOrder Navigation'.Split(' ')
$sources = @()
foreach ($f in $newer) { $sources += "$scripts\$f.cs" }
$sources += (Get-ChildItem "$tests\newer\*.cs").FullName
$sources += "$tests\LifecycleStub.cs"
Invoke-Tests 'newer' $sources @($config, $data) @('UNITY_EDITOR')

# The whole game must compile: player (also for Android and iOS), development player, editor.
$refs = @((Get-ChildItem (Join-Path $UnityData 'Managed\UnityEngine\UnityEngine*.dll')).FullName)
$refs += Join-Path $UnityData 'Managed\UnityEngine\Unity.Scripting.dll'
foreach ($n in 'UnityEngine.UI', 'Unity.TextMeshPro', 'Unity.InputSystem', 'Unity.RenderPipelines.Universal.Runtime', 'Unity.RenderPipelines.Universal.2D.Runtime', 'Unity.RenderPipelines.Core.Runtime') {
    $refs += Join-Path $project "Library\ScriptAssemblies\$n.dll"
}
$all = @((Get-ChildItem "$scripts\*.cs").FullName)
Invoke-Compile 'Player.dll' 'library' $all $refs @()
Invoke-Compile 'Development.dll' 'library' $all $refs @('UNITY_ENABLE_CHECKS')
Invoke-Compile 'Android.dll' 'library' $all $refs @('UNITY_ANDROID')
Invoke-Compile 'iOS.dll' 'library' $all $refs @('UNITY_IOS')
# A released game has no development tools.
$released = [Text.Encoding]::UTF8.GetString([IO.File]::ReadAllBytes("$out\Player.dll"))
foreach ($n in 'DevDiscard', 'DevDustBeforeWork', 'DevClayPit', 'DevPitBeaver', 'DevFullShown', 'DevShift', 'WindowClose', 'ScenarioFinish', 'DevMapTextsUnderWindow', 'DevIsolate', 'DevTextsOutside', 'MeasureWanted', 'ViolationsAllowed', 'DevSetBeavers', 'DumpLayout', 'DevBoxes', 'DevHouses', 'PlotsOverlap', 'SourcesInsideBase', 'DevEmptyBubbles', 'DevEmptySigns', 'DevShownUnderList', 'DevHudUnderWindow', 'DevHudColumnProblems', 'DevLevelPanelProblems', 'DevPlotPanel', 'DevLetters', 'DevShownUnder', 'DevButtonsHidden', 'DoneOk', 'DevFogLineOverlaps', 'DevOverlaps', 'DevHidden', 'ScenarioRunner', 'ScenarioParser', 'ScenarioHost', 'ScenarioDriver', 'ScenarioReport', 'DevDirectory', 'DevFrozen', 'DevTrade', 'DevSend', 'DevZoom', 'AddXpDebug', 'LevelUpDebug', 'DevView', 'XpToNextLevel', 'WholeWorldZoom', 'ZoomOutToFit', 'UiHidden', 'ApplyHideUi', 'AddToAll', 'DevInspector', 'AllowOffline', 'SimulateNoInternet', 'DevNewDay', 'New day (dev)', 'SimulateNoAd', 'DevFold', 'DevButton', 'DevGrid', 'DevGridMath', 'DevFogOverlaps', 'FogTextArea', 'ShortStatus', 'DevMoveTo', 'DevMoveBack', 'ButtonsInside', 'CameraTo', 'Grid (F8)', 'DevSetForester', 'DevNextForester', 'DevForester', 'Nursery level') {
    if ($released.Contains($n)) { $script:failed++; Write-Output "FAIL: the released game contains $n" }
    $script:total++
}
Invoke-Compile 'Assembly-CSharp.dll' 'library' $all $refs @('UNITY_EDITOR')
$editor = $refs + @((Get-ChildItem (Join-Path $UnityData 'Managed\UnityEngine\UnityEditor*.dll')).FullName) + "$out\Assembly-CSharp.dll"
Invoke-Compile 'Editor.dll' 'library' @((Get-ChildItem "$scripts\Editor\*.cs").FullName) $editor @('UNITY_EDITOR')

Write-Output ("compile: 6 builds OK, {0} warnings" -f $script:warnings)
Write-Output ("TOTAL: {0} checks, {1} failed" -f $script:total, $script:failed)
if ($script:failed -gt 0) { exit 1 }
exit 0
