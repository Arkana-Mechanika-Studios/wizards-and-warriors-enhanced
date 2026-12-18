# Windows regression check for publication, without compiling the game.
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'PublishArchives.ps1')

$build = if ($env:WW_BUILD_DIR) { $env:WW_BUILD_DIR } else { Join-Path $PSScriptRoot '..\..\build' }
$root = (New-Item -ItemType Directory -Force -Path $build).FullName
$test = (New-Item -ItemType Directory -Path (Join-Path $root ('publish-test-' + [guid]::NewGuid().ToString('N')))).FullName
$windows = 'Deep7-test-win-x64.zip'
$linux = 'Deep7-test-linux-x64.tar.gz'

function New-TestDownloads([string]$folder, [string]$version, [string[]]$archives) {
    foreach ($archive in $archives) {
        $path = Join-Path $folder $archive
        [IO.File]::WriteAllText($path, "$version $archive")
        [IO.File]::WriteAllText("$path.sha256", (Get-FileHash -LiteralPath $path).Hash)
    }
}

function Assert-TestDownload([string]$archive, [string]$version) {
    $path = Join-Path $test $archive
    if ([IO.File]::ReadAllText($path) -ne "$version $archive" -or
        [IO.File]::ReadAllText("$path.sha256") -ne (Get-FileHash -LiteralPath $path).Hash) {
        throw "Expected $version archive and matching checksum for $archive"
    }
}

try {
    New-TestDownloads $test 'old' @($windows)
    $stage = (New-Item -ItemType Directory -Path (Join-Path $test 'failed')).FullName
    New-TestDownloads $stage 'new' @($linux, $windows)

    # The final checksum is in use. The new Linux pair must disappear and the Windows pair must revert.
    $lock = [IO.File]::Open((Join-Path $test "$windows.sha256"), 'Open', 'Read', 'Read')
    try {
        Publish-ReleaseArchives $stage 'Deep7'
        throw 'Expected a sharing violation'
    } catch [IO.IOException] {
        if (($_.Exception.HResult -band 0xffff) -ne 32) { throw }
    } finally {
        $lock.Dispose()
    }
    Assert-TestDownload $windows 'old'
    if ((Test-Path -LiteralPath (Join-Path $test $linux)) -or (Test-Path -LiteralPath (Join-Path $test "$linux.sha256"))) {
        throw 'Incomplete publication left new downloads behind'
    }

    $stage = (New-Item -ItemType Directory -Path (Join-Path $test 'retry')).FullName
    New-TestDownloads $stage 'new' @($linux, $windows, 'unrelated.zip')
    Publish-ReleaseArchives $stage 'Deep7'
    if (Test-Path -LiteralPath (Join-Path $test 'unrelated.zip')) { throw 'Published an unrelated download' }
    Assert-TestDownload $windows 'new'
    Assert-TestDownload $linux 'new'
    Write-Host 'Archive rollback and retry passed'
} finally {
    $owned = Get-Item -LiteralPath $test
    if ($owned.Parent.FullName -eq $root -and $owned.Name -match '^publish-test-[0-9a-f]{32}$' -and !$owned.LinkType) {
        Remove-Item -LiteralPath $owned.FullName -Recurse -Force
    }
}
