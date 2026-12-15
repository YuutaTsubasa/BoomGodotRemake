#requires -Version 5.1
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '..'
$spec = Get-Content -LiteralPath "$root/Assets/Fonts/BarlowSemiCondensed.asset.json" -Raw | ConvertFrom-Json
if ($spec.revision -notmatch '^[0-9a-f]{40}$') { throw 'Pin a specific font revision.' }
foreach ($name in 'OFL.txt','BarlowSemiCondensed-SemiBold.ttf','BarlowSemiCondensed-ExtraBold.ttf','BarlowSemiCondensed-ExtraBoldItalic.ttf') {
    if ($spec.files.$name -notmatch '^[A-F0-9]{64}$') { throw "Missing digest for $name." }
    $file = "$root/Game/Generated/Fonts/$name"
    if ((Test-Path -LiteralPath $file) -and (Get-FileHash -LiteralPath $file).Hash -ne $spec.files.$name) {
        throw "Unexpected font file $name."
    }
}
Write-Host 'Pinned Barlow font references and local digests passed.'
