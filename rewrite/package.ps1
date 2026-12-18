<#
 Builds the player's package: the SDL host published as ONE self-contained single-file exe for win-x64 (the .NET runtime, the managed code and the compiled
 shaders packed inside; SDL3.dll stays beside it, loaded from the folder, never extracted at run time), the launcher program, the licence, the notices, the
 release notes (the changelog), the player's README and docs\ (settings, reporting a problem, known differences), zipped as Deep7-<version>-win-x64.zip with
 a .sha256 file beside it. Not trimmed: the settings are read by reflection (System.Text.Json) and the music decoder and the movie and sound paths load types
 by name, so trimming could break them silently; the size is the runtime's, not the program's.
 Usage, from anywhere:
     powershell -File rewrite\package.ps1            # build, zip, then check that the unpacked program starts
     powershell -File rewrite\package.ps1 -NoCheck   # build and zip only
     powershell -File rewrite\package.ps1 -Send      # also a .7z of the same files beside the zip, under 30 MB, to send a build to a play tester
     powershell -File rewrite\package.ps1 -Shots     # also the shots' check (shots.ps1) drawn by the packaged program: look at its summary before sending
 The version is Directory.Build.props' Version. Archives go to <build root>\package\ (WW_BUILD_DIR, else build\ beside rewrite\).
 Extract the archive to play. Packaging leaves existing installations and player files alone.
 A release needs DirectXShaderCompiler (BUILDING.md): without it the build stops (WWRequireShaders) rather than ship a host without shaders.
 The start check runs the unpacked program with --version, then its front end for a few frames on SDL's dummy video driver, without sound and
 without a game folder (the menu says so): that first start must write settings.json beside the program (nothing in %APPDATA%).
 The Linux x64 release is built beside it: the same program published for linux-x64
 (src\WW.Host.Sdl\Properties\PublishProfiles\linux-x64.pubxml) with libSDL3.so.0, the launcher script and the desktop-entries script, the same licence,
 notices and docs, packed as Deep7-<version>-linux-x64.tar.gz (with its .sha256) by packaging\PackTar.cs, which sets the Unix modes
 (a zip made on Windows has none) and checks the tarball statically: the files there, the program and the scripts executable, the ELF files x86-64.
 It cannot be started here. libSDL3.so.0 is built once into <build root>\sdl3-linux-x64\ by packaging\build_sdl3.sh in an Ubuntu 22.04 container
 (Docker needed the first time; delete the folder to build it again). -NoLinux builds the Windows zip only.
 The Deep7 Workshop (the translators' editor) is its own download, as Darklands Restoration's: for each system an archive whose one
 top folder is Workshop\ (the Workshop as one self-contained single-file program, WizardsAndWarriorsWorkshop, with the translator's guides and the sample
 shelf), unzipped into the game's folder: Deep7-Workshop-<version>-win-x64.zip and -linux-x64.tar.gz, each with its .sha256.
 The game's own zip and the -Send copy do not change. -NoWorkshop leaves it out.
#>
param([switch]$NoCheck, [switch]$Send, [switch]$Shots, [switch]$NoLinux, [switch]$NoWorkshop)
$ErrorActionPreference = 'Stop'
$rewrite = $PSScriptRoot
. (Join-Path $rewrite 'packaging\PublishArchives.ps1')
$project = Join-Path $rewrite 'src\WW.Host.Sdl\WW.Host.Sdl.csproj'
# new: no anonymous build statistics from Avalonia's build step (the Workshop)
$env:AVALONIA_TELEMETRY_OPTOUT = '1'
$buildRoot = if ($env:WW_BUILD_DIR) { $env:WW_BUILD_DIR } else { Join-Path (Split-Path $rewrite -Parent) 'build' }
$version = (dotnet msbuild $project -nologo -getProperty:Version).Trim()
if ($LASTEXITCODE -ne 0 -or $version -notmatch '^\d+\.\d+\.\d+') { throw "cannot read the version from Directory.Build.props: '$version'" }
$product = (dotnet msbuild $project -nologo -getProperty:Product).Trim()
if ($LASTEXITCODE -ne 0 -or $product -notmatch '^[A-Za-z0-9]+$') { throw "Invalid release name '$product'" }
$Runtime = 'win-x64'
$name = "$product-$version-$Runtime"
$packageRoot = Join-Path $buildRoot 'package'

# the player's documents, the same in both packages: each beside this script, or at the repository's top (where the public repository keeps the licence,
# the notices and the changelog); the changelog is the player's RELEASE_NOTES.md
$documents = @('LICENSE', 'THIRD-PARTY-NOTICES.md', 'RELEASE_NOTES.md', 'README.txt', 'docs\SETTINGS.md', 'docs\REPORTING.md', 'docs\KNOWN-DIFFERENCES.md', 'docs\FIXED.md', 'docs\BUGS.md', 'docs\MULTIPLAYER.md', 'docs\LOCALISATION.md', 'docs\TRANSLATING.md', 'packs\languages\README.txt')
function Add-Documents([string]$into) {
    foreach ($file in @(@('LICENSE', 'LICENSE'), @('THIRD-PARTY-NOTICES.md', 'THIRD-PARTY-NOTICES.md'), @('CHANGELOG.md', 'RELEASE_NOTES.md'), @('packaging\README.txt', 'README.txt'))) {
        $source = @((Join-Path $rewrite $file[0]), (Join-Path (Split-Path $rewrite -Parent) $file[0])) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
        if (-not $source) { throw "$($file[0]) is neither in $rewrite nor above it" }
        Copy-Item -LiteralPath $source (Join-Path $into $file[1])
    }
    Copy-Item -LiteralPath (Join-Path $rewrite 'packaging\docs') (Join-Path $into 'docs') -Recurse
    Copy-Item -LiteralPath (Join-Path $rewrite 'packaging\packs') (Join-Path $into 'packs') -Recurse    # packs\languages\README.txt: where the packs go
}
# nothing a player does not need: no documentation files, symbols or debugger and dump tools (only a stage's own files are removed)
function Remove-Unneeded([string]$from) {
    Get-ChildItem -LiteralPath $from -Recurse -File | Where-Object {
        $_.Extension -in '.pdb', '.xml', '.dbg' -or $_.Name -in 'createdump.exe', 'createdump', 'mscordbi.dll', 'mscordaccore.dll', 'mscordaccore_amd64_amd64_*.dll', 'libmscordbi.so', 'libmscordaccore.so' -or $_.Name -like 'Microsoft.DiaSymReader*'
    } | Remove-Item -Force
}
# a zip of a folder, the folder as its one top folder: each entry named with '/' between its folders, as the zip format asks (Windows PowerShell's
# Compress-Archive writes '\', which unzip on Linux and macOS warns about and turns into odd file names); then checked that no entry name holds '\'
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
function New-Zip([string]$folder, [string]$archive) {
    $top = Split-Path $folder -Leaf
    $root = (Get-Item -LiteralPath $folder).FullName.TrimEnd('\') + '\'
    $zipFile = [System.IO.Compression.ZipFile]::Open($archive, [System.IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($item in Get-ChildItem -LiteralPath $folder -Recurse -Force) {
            $entry = "$top/" + $item.FullName.Substring($root.Length).Replace('\', '/')
            if ($item.PSIsContainer) {
                # an empty folder is kept as its own entry (a folder with files comes with them)
                if (-not (Get-ChildItem -LiteralPath $item.FullName -Force | Select-Object -First 1)) { $null = $zipFile.CreateEntry("$entry/") }
            } else {
                $null = [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zipFile, $item.FullName, $entry, [System.IO.Compression.CompressionLevel]::Optimal)
            }
        }
    } finally {
        $zipFile.Dispose()
    }
    Assert-ZipNames $archive
}
function Assert-ZipNames([string]$archive) {
    $zipFile = [System.IO.Compression.ZipFile]::OpenRead($archive)
    try {
        $bad = @($zipFile.Entries | Where-Object { $_.FullName.Contains('\') } | Select-Object -First 3 | ForEach-Object { $_.FullName })
        if ($bad.Count -gt 0) { throw "$archive has entry names with '\': $($bad -join ', ')" }
    } finally {
        $zipFile.Dispose()
    }
}
# the single-file program holds the runtime and the managed code: these must not lie beside it
function Assert-SingleFile([string]$in, [string[]]$loose) {
    foreach ($file in $loose) {
        if (Test-Path -LiteralPath (Join-Path $in $file)) { throw "$file lies beside the program: it was not packed into the single file" }
    }
}

function New-WindowsArchive([string]$staging, [string]$stage, [string]$zip) {
    dotnet publish $project -nologo -v q -nodeReuse:false -m:2 -c Release -r $Runtime --self-contained true -o $stage `
        -p:WWRequireShaders=true -p:DebugType=None -p:DebugSymbols=false -p:SatelliteResourceLanguages=en `
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=false -p:IncludeAllContentForSelfExtract=false `
        -p:GenerateDocumentationFile=false -p:PublishTrimmed=false
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed ($LASTEXITCODE)" }

    # the program under the product's name: the .NET app host finds WW.Host.Sdl.dll by the name written into it, not by its own file name
    Rename-Item -LiteralPath (Join-Path $stage 'WW.Host.Sdl.exe') 'WizardsAndWarriorsEnhanced.exe'
    # the launcher program beside it: a small .NET Framework program that starts the game program with --setup (WW.Host.Launcher)
    $launcherProject = Join-Path $rewrite 'src\WW.Host.Launcher\WW.Host.Launcher.csproj'
    $launcherOut = Join-Path $staging 'launcher'
    dotnet publish $launcherProject -nologo -v q -nodeReuse:false -c Release -o $launcherOut
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish of the launcher failed ($LASTEXITCODE)" }
    Copy-Item -LiteralPath (Join-Path $launcherOut 'Wizards & Warriors Enhanced Launcher.exe') $stage

    Add-Documents $stage
    Remove-Unneeded $stage
    foreach ($needed in @('WizardsAndWarriorsEnhanced.exe', 'Wizards & Warriors Enhanced Launcher.exe', 'SDL3.dll') + $documents) {
        if (-not (Test-Path -LiteralPath (Join-Path $stage $needed))) { throw "the package lacks $needed" }
    }
    Assert-SingleFile $stage @('coreclr.dll', 'WW.Host.Sdl.dll', 'WW.Host.Common.dll', 'NLayer.dll', 'System.Private.CoreLib.dll', 'WizardsAndWarriorsEnhanced.dll')
    New-Zip $stage $zip
    $hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    Set-Content -LiteralPath "$zip.sha256" -Value "$hash  $name.zip" -Encoding ascii
    $size = (Get-Item -LiteralPath $zip).Length
    Write-Host ("{0}: {1:N1} MB ({2} files)" -f $zip, ($size / 1MB), (Get-ChildItem -LiteralPath $stage -Recurse -File).Count)
}

# the Linux x64 release: published for linux-x64, packed as a tarball with Unix modes and checked statically (it cannot be started here)
function New-LinuxArchive([string]$staging) {
    $linuxName = "$product-$version-linux-x64"
    $linuxStage = Join-Path $staging $linuxName
    $tarball = Join-Path $staging "$linuxName.tar.gz"
    # SDL3 for Linux: built once from the Windows SDL3.dll's source in an Ubuntu 22.04 container (packaging/build_sdl3.sh), kept in the build root
    $sdlFolder = Join-Path $buildRoot 'sdl3-linux-x64'
    $sdl = Join-Path $sdlFolder 'libSDL3.so.0'
    if (-not (Test-Path -LiteralPath $sdl)) {
        if (-not (Get-Command docker -ErrorAction SilentlyContinue)) { throw "the Linux release needs $sdl, built with Docker (packaging\build_sdl3.sh): Docker is not installed (or use -NoLinux)" }
        New-Item -ItemType Directory -Force $sdlFolder | Out-Null
        & docker run --rm -v "${rewrite}:/src:ro" -v "${sdlFolder}:/out" ubuntu:22.04 sh /src/packaging/build_sdl3.sh /out
        if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $sdl)) { throw "building libSDL3.so.0 in Docker failed ($LASTEXITCODE): is Docker running?" }
    }
    dotnet publish $project -nologo -v q -nodeReuse:false -m:2 -p:PublishProfile=linux-x64 -o $linuxStage -p:WWRequireShaders=true "-p:WWLinuxSdl=$sdl"
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish for linux-x64 failed ($LASTEXITCODE)" }
    Rename-Item -LiteralPath (Join-Path $linuxStage 'WW.Host.Sdl') 'WizardsAndWarriorsEnhanced'
    Add-Documents $linuxStage
    # the icon install-desktop-entries looks for beside itself (the user's own art, packaging/icon)
    Copy-Item -LiteralPath (Join-Path $rewrite 'packaging\icon\WizardsAndWarriorsEnhanced.png') (Join-Path $linuxStage 'WizardsAndWarriorsEnhanced.png')
    Remove-Unneeded $linuxStage
    Assert-SingleFile $linuxStage @('libcoreclr.so', 'WW.Host.Sdl.dll', 'WW.Host.Common.dll', 'NLayer.dll', 'System.Private.CoreLib.dll', 'WizardsAndWarriorsEnhanced.dll', 'libSDL3.so', 'SDL3.dll')
    # pack and check: the program and the scripts executable, the ELF files (the program, libSDL3.so.0) x86-64, every file the player needs there
    $packArguments = @('--exec', 'WizardsAndWarriorsEnhanced', '--exec', 'WizardsAndWarriorsEnhanced-Launcher', '--exec', 'install-desktop-entries', '--exec', 'libSDL3.so.0')
    foreach ($needed in $documents) { $packArguments += @('--need', $needed.Replace('\', '/')) }
    $packArguments += @('--need', 'WizardsAndWarriorsEnhanced.png')
    dotnet run (Join-Path $rewrite 'packaging\PackTar.cs') -- $linuxStage $tarball @packArguments
    if ($LASTEXITCODE -ne 0) { throw "packing or checking $tarball failed ($LASTEXITCODE)" }
    $linuxHash = (Get-FileHash -LiteralPath $tarball -Algorithm SHA256).Hash.ToLowerInvariant()
    Set-Content -LiteralPath "$tarball.sha256" -Value "$linuxHash  $linuxName.tar.gz" -Encoding ascii
    Write-Host ("{0}: {1:N1} MB ({2} files; Linux: not started here)" -f $tarball, ((Get-Item -LiteralPath $tarball).Length / 1MB), (Get-ChildItem -LiteralPath $linuxStage -Recurse -File).Count)
}

# the W&W Workshop, its own download (as Darklands Restoration's): Workshop\ as the archive's one top folder, unzipped into the game's folder; the
# Workshop finds the game's program in the folder above its own, and the game's packs\languages there
function New-WorkshopArchives([string]$staging) {
    $workshopNeeds = @('LICENSE', 'THIRD-PARTY-NOTICES.md', 'docs\TRANSLATING.md', 'docs\LOCALISATION.md', 'examples\sample-languages\sample-de\pack.json',
        'examples\sample-languages\sample-fr\pack.json', 'examples\sample-languages\sample-ru\pack.json',
        # the licences of the fonts the Workshop draws with (Inter, the launcher's Cinzel), which its build copies beside it
        'OFL-Inter.txt', 'OFL-Cinzel.txt')
    $workshopProject = Join-Path $rewrite 'src\WW.Workshop\WW.Workshop.csproj'
    foreach ($rid in @('win-x64') + $(if ($NoLinux) { @() } else { @('linux-x64') })) {
        $windows = $rid -eq 'win-x64'
        $workshopName = "$product-Workshop-$version-$rid"
        $workshopRoot = Join-Path $staging $workshopName
        $workshopStage = Join-Path $workshopRoot 'Workshop'
        $archive = Join-Path $staging ($workshopName + $(if ($windows) { '.zip' } else { '.tar.gz' }))
        dotnet publish $workshopProject -nologo -v q -nodeReuse:false -m:2 "-p:PublishProfile=$rid" -o $workshopStage
        if ($LASTEXITCODE -ne 0) { throw "dotnet publish of the Workshop for $rid failed ($LASTEXITCODE)" }
        # the program under the product's name, as the game's (the app host finds WW.Workshop.dll by the name written into it)
        $program = if ($windows) { 'WizardsAndWarriorsWorkshop.exe' } else { 'WizardsAndWarriorsWorkshop' }
        Rename-Item -LiteralPath (Join-Path $workshopStage $(if ($windows) { 'WW.Workshop.exe' } else { 'WW.Workshop' })) $program
        foreach ($file in 'LICENSE', 'THIRD-PARTY-NOTICES.md') {
            $source = @((Join-Path $rewrite $file), (Join-Path (Split-Path $rewrite -Parent) $file)) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
            if (-not $source) { throw "$file is neither in $rewrite nor above it" }
            Copy-Item -LiteralPath $source (Join-Path $workshopStage $file)
        }
        Remove-Unneeded $workshopStage
        foreach ($needed in @($program) + $workshopNeeds) {
            if (-not (Test-Path -LiteralPath (Join-Path $workshopStage $needed))) { throw "the Workshop's package lacks $needed" }
        }
        # the Workshop writes its settings.json beside itself at its first run: a package must not carry one (a copy would inherit another's packs)
        if (Test-Path -LiteralPath (Join-Path $workshopStage 'settings.json')) { throw "the Workshop's package holds a settings.json" }
        Assert-SingleFile $workshopStage @('WW.Workshop.dll', 'WW.Workshop.Text.dll', 'WW.Host.Common.dll', 'Avalonia.dll', 'AvaloniaEdit.dll', 'System.Private.CoreLib.dll')
        if ($windows) {
            New-Zip $workshopStage $archive
        } else {
            $packArguments = @('--exec', $program)
            foreach ($needed in $workshopNeeds) { $packArguments += @('--need', $needed.Replace('\', '/')) }
            dotnet run (Join-Path $rewrite 'packaging\PackTar.cs') -- $workshopStage $archive @packArguments
            if ($LASTEXITCODE -ne 0) { throw "packing or checking $archive failed ($LASTEXITCODE)" }
        }
        $workshopHash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
        Set-Content -LiteralPath "$archive.sha256" -Value "$workshopHash  $(Split-Path $archive -Leaf)" -Encoding ascii
        Write-Host ("{0}: {1:N1} MB (the Workshop)" -f $archive, ((Get-Item -LiteralPath $archive).Length / 1MB))
    }
}

# the start check, on a fresh unpacked copy of the zip
function Test-ReleaseArchive([string]$staging, [string]$zip) {
    $check = Join-Path $staging 'check'
    Expand-Archive -LiteralPath $zip -DestinationPath $check
    $exe = Join-Path $check "$name\WizardsAndWarriorsEnhanced.exe"
    $line = (& $exe --version | Out-String).Trim()
    if ($LASTEXITCODE -ne 0 -or $line -ne "$product $version") { throw "--version printed '$line' (exit $LASTEXITCODE)" }
    Write-Host "--version: $line"
    # a first start writes its settings beside the program, and nowhere else (the user's real settings must not be touched: check %APPDATA% as it was)
    $settings = Join-Path (Split-Path $exe -Parent) 'settings.json'
    $appDataSettings = Join-Path ([Environment]::GetFolderPath('ApplicationData')) 'WizardsAndWarriorsEnhanced\settings.json'
    $appDataBefore = if (Test-Path -LiteralPath $appDataSettings) { (Get-Item -LiteralPath $appDataSettings).LastWriteTimeUtc } else { $null }
    $video = $env:SDL_VIDEODRIVER
    $sound = $env:WW_NO_SOUND
    $env:SDL_VIDEODRIVER = 'dummy'
    $env:WW_NO_SOUND = '1'
    try {
        $run = Start-Process -FilePath $exe -ArgumentList '--no-sound', '--frames', '120' -WindowStyle Hidden -PassThru `
            -RedirectStandardOutput (Join-Path $check 'stdout.txt') -RedirectStandardError (Join-Path $check 'stderr.txt')
        Wait-ReleaseProgram $run 'front end'
        if (-not (Test-Path -LiteralPath $settings)) { throw "a first start did not write settings.json beside the program ($settings)" }

        # The launcher starts a separate game process with --setup, then exits.
        $launcher = Join-Path $check "$name\Wizards & Warriors Enhanced Launcher.exe"
        $started = Get-Date
        $null = & $launcher '--no-sound' '--frames' '120'
        if ($LASTEXITCODE -ne 0) { throw "the launcher program ended with $LASTEXITCODE" }
        # the game program it started (this package's copy) runs on its own: wait for it to end
        $game = $null
        while (-not $game -and ((Get-Date) - $started).TotalSeconds -lt 30) {
            $game = Get-Process -Name 'WizardsAndWarriorsEnhanced' -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe } | Select-Object -First 1
            if (-not $game) { Start-Sleep -Milliseconds 200 }
        }
        if (-not $game) { throw 'Could not verify the game process started by the launcher' }
        Wait-ReleaseProgram $game 'launcher child'
    } finally {
        $env:SDL_VIDEODRIVER = $video
        $env:WW_NO_SOUND = $sound
    }
    $appDataAfter = if (Test-Path -LiteralPath $appDataSettings) { (Get-Item -LiteralPath $appDataSettings).LastWriteTimeUtc } else { $null }
    if ($appDataAfter -ne $appDataBefore) { throw 'the startup check wrote into %APPDATA%' }
    Write-Host 'Checked portable settings and unchanged AppData settings'
}

function Wait-ReleaseProgram([System.Diagnostics.Process]$program, [string]$label) {
    # Windows PowerShell needs the handle before the process exits to read its exit code.
    $null = $program.Handle
    if (-not $program.WaitForExit(120000)) { $program.Kill(); throw "$label did not exit within 120 seconds" }
    if ($program.ExitCode -ne 0) { throw "$label exited with code $($program.ExitCode)" }
    Write-Host "$label passed the 120-frame startup check"
}

# Players can have saves in a previously unpacked release. Build and check in a private directory.
$packageRoot = (New-Item -ItemType Directory -Force -Path $packageRoot).FullName
$staging = (New-Item -ItemType Directory -Path (Join-Path $packageRoot ('.stage-' + [guid]::NewGuid().ToString('N')))).FullName
$published = $false
try {
    $stage = Join-Path $staging $name
    $zip = Join-Path $staging "$name.zip"
    $sevenZip = Join-Path $staging "$name.7z"
    New-WindowsArchive $staging $stage $zip
    if (-not $NoLinux) { New-LinuxArchive $staging }
    if (-not $NoWorkshop) { New-WorkshopArchives $staging }

    # the play tester's copy: the zip is over the 30 MB a file may have when sent from a session; 7-Zip's LZMA2 makes the same files about 27 MB
    if ($Send) {
        $sevenZipExe = Join-Path $env:ProgramFiles '7-Zip\7z.exe'
        if (-not (Test-Path -LiteralPath $sevenZipExe)) { throw "-Send needs 7-Zip: $sevenZipExe not found" }
        & $sevenZipExe a -t7z -mx=9 -m0=lzma2 -md=256m $sevenZip $stage | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "7-Zip ended with $LASTEXITCODE" }
        Write-Host ("{0}: {1:N1} MB" -f $sevenZip, ((Get-Item -LiteralPath $sevenZip).Length / 1MB))
    }
    # new: -Shots: the comparison pictures of the packaged program (shots.ps1); it reports and does not stop the package
    if ($Shots) {
        & powershell -NoProfile -File (Join-Path $rewrite 'shots.ps1') -Exe (Join-Path $stage 'WizardsAndWarriorsEnhanced.exe')
        if ($LASTEXITCODE -ne 0) { Write-Warning "the shots' check ended with $LASTEXITCODE (1: a spot changed or got worse; see its summary.md before sending)" }
    }
    if (-not $NoCheck) { Test-ReleaseArchive $staging $zip }

    Publish-ReleaseArchives $staging $product
    $published = $true
    Write-Host "Published archives and checksums in $packageRoot"
} finally {
    $owned = Get-Item -LiteralPath $staging -Force
    $previous = Join-Path $staging 'previous'
    if (!$published -and [IO.Directory]::Exists($previous) -and [IO.Directory]::GetFiles($previous).Length) {
        Write-Warning "Could not restore every archive. Previous files are in $previous"
    } elseif ($owned.Parent.FullName -eq $packageRoot -and $owned.Name -match '^\.stage-[0-9a-f]{32}$' -and !$owned.LinkType) {
        Remove-Item -LiteralPath $owned.FullName -Recurse -Force
    }
}
