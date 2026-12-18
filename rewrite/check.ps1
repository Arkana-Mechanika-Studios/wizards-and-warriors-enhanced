<#
 One command for every gate of the rewrite: build (warnings are errors, XML docs required) and all tests
 (architecture, traceability, no game bytes, readers). Usage, from anywhere:
     powershell -File code\rewrite\check.ps1                # tests needing the game report "NOT RUN" without a game folder
     powershell -File code\rewrite\check.ps1 -RequireGame   # a missing game folder fails the run
     powershell -File code\rewrite\check.ps1 -Sequential    # one test project at a time, whatever memory is free
     powershell -File code\rewrite\check.ps1 -Only Runner,Host   # a small change: only these test projects and Architecture
     powershell -File code\rewrite\check.ps1 -Quick          # leaves out the tests marked [Trait("Speed", "Slow")] (5 s or more each: the replays of the
                                                             # original's recordings, the oracles); with -Only too
 The full gate (no -Only, no -Quick) still runs before a worker's branch is merged, before a build is sent out and before a push.
 Side by side: -Quick and -Only runs (about 2 minutes), and the full gate with -Parallel. The full gate runs its projects one at a time by default
 (about 15 minutes): side by side it took 10.5 and a load-sensitive test failed in it (2026-12-03).
 Tools 1 (2026-12-04): the two load-sensitive tests are fixed at their cause, both a wall clock read by the code under test.
 MenusHostTests.TheOriginalsMainMenuStartsTheTownShowsTheCreditsAndQuits (Host) read "intro: 11 of 3899 frames": a slow turn decoded
 two frames at once past the scripted ten; MoviePlayer.Turn now takes a last frame and a scripted run's movie stops at ten
 (MoviePlayerTests.ATurnStopsAtItsLastFrame). ScreenEffectsTests.TheBuildingGrowsOverTheHubThenShowsWhole (Host.Common) saw the building
 whole: the wipe ran on its own stopwatch and a painting slower than its 96 ms ended it; the wipe now reads the painter's EffectsClockMs
 (was FadeClockMs, the fades' only), which the test drives. Then -Parallel passed whole, 10.5 minutes.
 Tools 2 (2026-12-05): a host program started by WW.Host.Tests (HostProcess, the only place they start one) sometimes exited with 0xC0000142
 (STATUS_DLL_INIT_FAILED: Windows failed a DLL's start before the program ran, under memory pressure) in November's gates
 (townrec2 gate1: TheSettingsMenuWritesTheSettingsFile, TheMenusAreDrawnIntoPictures; voyages1 gate1: HeadlessSdlAndEngineStyleHosts...).
 HostProcess now starts such a host once more after 2 s when that exact code comes with no output, and prints a "HostProcess: ... started
 once more" line (also appended to host-retries.log in WW.Host.Tests' build folder: xunit shows no console); any other exit code, or
 a second 0xC0000142, still fails the test. Two -Parallel runs under load (10-11 GB free, another project's tests running) passed whole
 without it: not reproduced.
 The game folder comes from WW_GAME_DIR or code\local\rewrite-game-dir.txt (a game COPY, never the install).
 Memory: all test projects at once peak at about 4.5 GB (the runner's alone about 2.4 GB). With less than
 $ParallelFreeGB free the projects run one after another (peak about 2.4 GB, a few minutes longer) instead of
 risking a low-memory stop. No build node stays behind (-nodeReuse:false).
#>
param([switch]$RequireGame, [switch]$Sequential, [string[]]$Only, [switch]$Quick, [switch]$Parallel, [double]$ParallelFreeGB = 10)
$ErrorActionPreference = 'Stop'
# new: no anonymous build statistics from Avalonia's build step (the Workshop)
$env:AVALONIA_TELEMETRY_OPTOUT = '1'
if ($RequireGame) { $env:WW_REQUIRE_GAME = '1' }
$sln = Join-Path $PSScriptRoot 'WW.slnx'

# -Only: the named test projects (WW.<name>.Tests) and always Architecture
$projects = @(Get-ChildItem (Join-Path $PSScriptRoot 'tests') -Directory -Filter '*.Tests')
if ($Only) {
    $wanted = @($Only | ForEach-Object { "WW.$_.Tests" }) + 'WW.Architecture.Tests'
    $missing = @($wanted | Where-Object { $_ -notin $projects.Name })
    if ($missing) { throw "no such test project: $($missing -join ', ')" }
    $projects = @($projects | Where-Object { $_.Name -in $wanted })
}

# -Quick: the slow tests are left out
$filter = if ($Quick) { @('--filter', 'Speed!=Slow') } else { @() }

dotnet build $sln -nologo -v q -nodeReuse:false
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$freeGB = (Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory / 1MB
if (($Quick -or $Only -or $Parallel) -and -not $Sequential -and $freeGB -ge $ParallelFreeGB) {
    # minimal prints a failed test's message; plain -v q hides it
    if (-not $Only) {
        # the solution: dotnet test runs its test projects side by side
        dotnet test $sln --no-build -nologo -v q --logger "console;verbosity=minimal" @filter
        exit $LASTEXITCODE
    }
    # the chosen projects side by side, each its own process
    $runs = foreach ($project in $projects) {
        Start-Process dotnet -ArgumentList (@('test', "`"$($project.FullName)`"", '--no-build', '-nologo', '-v', 'q', '--logger', '"console;verbosity=minimal"') + $filter) `
            -NoNewWindow -PassThru
    }
    $runs | Wait-Process
    $failed = @($runs | Where-Object { $_.ExitCode -ne 0 }).Count
    exit $failed
}

Write-Host ("{0:N1} GB free: test projects one at a time" -f $freeGB)
$failed = 0
foreach ($project in $projects) {
    dotnet test $project.FullName --no-build -nologo -v q --logger "console;verbosity=minimal" @filter
    if ($LASTEXITCODE -ne 0) { $failed = $LASTEXITCODE }
}
exit $failed
