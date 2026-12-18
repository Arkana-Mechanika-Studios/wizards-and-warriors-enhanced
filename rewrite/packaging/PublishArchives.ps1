# Publish only the archives in this build's private staging directory.
# Keep the previous files there until every archive and checksum has been replaced.
function Publish-ReleaseArchives([string]$staging, [string]$product) {
    $destination = Split-Path $staging -Parent
    $files = Get-ChildItem -LiteralPath $staging -File -Filter "$product-*" | Sort-Object Name
    if (!$files) { throw "No $product downloads in $staging" }
    $previous = (New-Item -ItemType Directory -Path (Join-Path $staging 'previous')).FullName
    $complete = $false
    try {
        foreach ($file in $files) {
            $target = Join-Path $destination $file.Name
            if ([IO.File]::Exists($target)) {
                [IO.File]::Replace($file.FullName, $target, (Join-Path $previous $file.Name))
            } else {
                [IO.File]::Move($file.FullName, $target)
            }
        }
        $complete = $true
    } finally {
        if (-not $complete) {
            # A source disappears only when its move succeeds. Undo first-time downloads too.
            foreach ($file in $files) {
                $target = Join-Path $destination $file.Name
                $backup = Join-Path $previous $file.Name
                if ([IO.File]::Exists($backup)) {
                    [IO.File]::Replace($backup, $target, $file.FullName)
                } elseif (-not [IO.File]::Exists($file.FullName)) {
                    [IO.File]::Move($target, $file.FullName)
                }
            }
        }
    }
}
