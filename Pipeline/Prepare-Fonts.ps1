#requires -Version 5.1
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '..'
$spec = Get-Content -LiteralPath "$root/Assets/Fonts/BarlowSemiCondensed.asset.json" -Raw | ConvertFrom-Json
$folder = "$root/Game/Generated/Fonts"
New-Item -ItemType Directory -Force -Path $folder | Out-Null
foreach ($name in 'OFL.txt','BarlowSemiCondensed-SemiBold.ttf','BarlowSemiCondensed-ExtraBold.ttf','BarlowSemiCondensed-ExtraBoldItalic.ttf') {
    $path = Join-Path $folder $name
    if (!(Test-Path -LiteralPath $path)) {
        $url = ($spec.source -f $spec.revision) + $name
        try {
            Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile "$path.tmp" -TimeoutSec 15
        } catch {
            Write-Warning "Cannot download $name. Using available fonts."
            break
        }
        if ((Get-FileHash -LiteralPath "$path.tmp").Hash -ne $spec.files.$name) {
            throw "Unexpected font download for $name."
        }
        Move-Item -LiteralPath "$path.tmp" -Destination $path
    }
    if ((Get-FileHash -LiteralPath $path).Hash -ne $spec.files.$name) {
        throw "Unexpected local font file $name."
    }
}
