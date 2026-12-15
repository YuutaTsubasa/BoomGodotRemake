#requires -Version 5.1
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$revision = '0fa163acf285b5c6aa0953dbce94a1befc1ad2a2'
$archiveHash = '424979A10A2BEF5CA520B4862920BC32FCB067D7421C537BAF9108B316771CAC'
$base = '.tools/YuutaTsubasa-BoomTrilogyRemake-0fa163a'
$project = "$base/src/Boom.AssetLinks"
$cli = "$project/bin/Release/net11.0/Boom.AssetLinks.dll"
$archive = '.tools/reference-code.zip'
$stage = 'Game/Generated/Stages'
$cache = 'private/stages'

function Initialize-AssetLinks {
    if (!(Test-Path $archive)) {
        Invoke-WebRequest "https://api.github.com/repos/YuutaTsubasa/BoomTrilogyRemake/zipball/$revision" -OutFile $archive
    }
    if ((Get-FileHash $archive).Hash -ne $archiveHash) {
        throw 'Unexpected AssetLinks source archive. Check the pinned revision and archive checksum.'
    }
    if (!(Test-Path $project)) {
        tar -xf $archive -C .tools
        if ($LASTEXITCODE) { throw 'Cannot unpack AssetLinks.' }
    }
    if (!(Test-Path $cli)) {
        dotnet build $project -c Release -m:4
        if ($LASTEXITCODE) { throw 'Cannot build AssetLinks.' }
    }
}

function Convert-LocalStage {
    param($Recipe, $Rom, $Destination, $Reference)
    $export = Join-Path $PSScriptRoot 'Pipeline/Export-StageData.ps1'
    $id = $Recipe.source
    $link = "$base/assets/links/$id.asset.json"
    switch ($Recipe.action) {
        'cook-sc-hero' {
            $archive = "$cache/sc-beach.asan"
            & $export -Arguments @($cli, 'read-cci', $Rom, $id) -Destination $archive
            $images = @()
            foreach ($texture in $Recipe.textures) {
                $name = "sc.hero.$($images.Count)"
                $file = "$cache/$name.asset.json"
                @{
                    version = 1; game = 'sc'; kind = 'texture'; format = 'png'
                    id = $name; source = $id; parameters = @{ selector = $texture }
                } | ConvertTo-Json | Set-Content -Encoding ascii -LiteralPath $file
                dotnet $cli import-cci $Rom $file $cache
                if ($LASTEXITCODE) { throw "Cannot import $texture." }
                $images += "$cache/$name.png"
            }
            dotnet run --project Pipeline -- --sc-hero $Reference $archive $Destination @images
            if ($LASTEXITCODE) { throw "Cannot build the SC character." }
        }
        'import-cci' {
            dotnet $cli import-cci $Rom $link $cache
            if ($LASTEXITCODE) { throw "Cannot import $id." }
            $format = (Get-Content -Raw -LiteralPath $link | ConvertFrom-Json).format
            Copy-Item -LiteralPath "$cache/$id.$format" -Destination $Destination
        }
        { $_ -in 'title-island','title-camera','title-overlay' } {
            $archive = "$cache/$($Recipe.output).asan"
            & $export -Arguments @($cli, 'read-cci', $Rom, $id) -Destination $archive
            $world = $archive
            if ($Recipe.action -ne 'title-island') {
                $world = if ($Recipe.action -eq 'title-camera') { $Destination } else { "$archive.world" }
                dotnet run --project Pipeline -- --title $Reference $archive $world
                if ($LASTEXITCODE) { throw "Cannot decode $id." }
            }
            if ($Recipe.action -ne 'title-camera') {
                & $export -Arguments @($cli, 'cook-handheld-scene', $archive, $world, $Recipe.game) -Destination $Destination
            }
        }
        'read-cci' {
            & $export -Arguments @($cli, 'read-cci', $Rom, $id) -Destination $Destination
        }
        'cook-lyric-opening' {
            $disc = [IO.Path]::ChangeExtension($Rom,'.disckey')
            $terrain = "$base/assets/cook/rol.opening-arena.json"
            & $export -Arguments @($cli, $Recipe.action, $link, $terrain, $Rom, $disc, '__ROMs__/wiiu-common.key') -Destination $Destination
        }
        { $_ -in 'cook-lyric-hero','cook-lyric-level-link','cook-lyric-scene','cook-lyric-character' } {
            $disc = [IO.Path]::ChangeExtension($Rom,'.disckey')
            & $export -Arguments @($cli, $Recipe.action, $link, $Rom, $disc, '__ROMs__/wiiu-common.key') -Destination $Destination
        }
        default { throw "Unknown action for $id." }
    }
    if (!(Get-Item -LiteralPath $Destination).Length) { throw "Cannot build $id." }
}

New-Item -ItemType Directory -Force -Path .tools,$cache,$stage | Out-Null
New-Item -ItemType File -Force -Path "$stage/.gdignore" | Out-Null
$ready = $false
foreach ($file in Get-ChildItem Assets/Stages/*.asset.json) {
    $recipe = Get-Content -Raw -LiteralPath $file.FullName | ConvertFrom-Json
    if ($recipe.game -notin 'RiseOfLyric','FireAndIce','ShatteredCrystal' -or
        $recipe.output -notmatch '^[A-Za-z0-9.]+\.(png|json|glb|dat)$' -or
        $file.Name -cne "$($recipe.output).asset.json") { throw "Invalid stage reference $file." }
    $source = (Get-Content -Raw "Assets/$($recipe.game).ogv.asset.json" | ConvertFrom-Json).source
    $rom = Get-Item -LiteralPath "__ROMs__/$source" -ErrorAction SilentlyContinue
    if (!$rom) { continue }
    $name = $recipe.output
    $output = if ($name.EndsWith('.png')) { "Game/Generated/$name" } else { "$stage/$name" }
    $stamp = "$cache/$name.digest"
    $key = "$revision-$((Get-FileHash $file.FullName).Hash)-$($rom.Length)-$($rom.LastWriteTimeUtc.Ticks)"
    if ($recipe.action -in 'title-camera','title-overlay') {
        $key += "-$((Get-FileHash 'Pipeline/TitleArchive.cs').Hash)"
    }
    if ($recipe.action -eq 'cook-sc-hero') {
        $sources = Get-Item Pipeline/Crystal*.cs,Pipeline/TitleArchive.cs,Pipeline/Program.cs,Prepare-Stages.ps1
        $key += '-' + (($sources | Sort-Object FullName | Get-FileHash).Hash -join '-')
    }
    if ((Test-Path $output) -and (Test-Path $stamp) -and
        (Get-Content -LiteralPath $stamp) -eq "$key-$((Get-FileHash $output).Hash)") { continue }
    if (!$ready) {
        Initialize-AssetLinks
        $ready = $true
    }
    Convert-LocalStage $recipe $rom.FullName "$cache/$name.tmp" $file.FullName
    Move-Item -Force -LiteralPath "$cache/$name.tmp" -Destination $output
    Set-Content -LiteralPath $stamp -Value "$key-$((Get-FileHash $output).Hash)"
    Write-Host "Built $name."
}

$export = Join-Path $PSScriptRoot 'Pipeline/Export-StageData.ps1'
foreach ($file in Get-ChildItem Assets/Devices/*.asset.json -ErrorAction SilentlyContinue) {
    $recipe = Get-Content -Raw -LiteralPath $file.FullName | ConvertFrom-Json
    if (!$recipe.output -or !$recipe.geometry -or !$recipe.movingParts) { continue }
    $game = if ($recipe.game) { $recipe.game } else { 'ShatteredCrystal' }
    if ($game -notin 'RiseOfLyric','FireAndIce','ShatteredCrystal') { throw "Invalid device game in $file." }
    $source = (Get-Content -Raw "Assets/$game.ogv.asset.json" | ConvertFrom-Json).source
    $rom = Get-Item -LiteralPath "__ROMs__/$source" -ErrorAction SilentlyContinue
    if (!$rom) { continue }
    $name = $recipe.output
    $deviceDir = "private/devices/$($recipe.source.TrimStart('/'))"
    $extracted = "$deviceDir/$($recipe.geometry).glb"
    $output = "$stage/Devices/$name"
    $stamp = "$cache/Devices.$name.digest"
    $sources = Get-Item Pipeline/CrystalDevice.cs,Pipeline/CrystalSection.cs,Pipeline/DeviceAsset.cs,Pipeline/DeviceRecipe.cs,Pipeline/Program.cs,Prepare-Stages.ps1
    $key = "$revision-$((Get-FileHash $file.FullName).Hash)-$($rom.Length)-$($rom.LastWriteTimeUtc.Ticks)-" + (($sources | Sort-Object FullName | Get-FileHash).Hash -join '-')
    if ((Test-Path -LiteralPath $output) -and (Test-Path -LiteralPath $extracted) -and (Test-Path -LiteralPath $stamp) -and
        (Get-Content -LiteralPath $stamp) -eq "$key-$((Get-FileHash $output).Hash)") { continue }
    if (!$ready) {
        Initialize-AssetLinks
        $ready = $true
    }
    $archive = "$cache/sc-beach.asan"
    if (!(Test-Path -LiteralPath $archive) -or !(Get-Item -LiteralPath $archive).Length -or
        $recipe.source -ne '/Levels/Coast/Beach01/All_Combined.asan.cooked') {
        $archive = "$cache/device.$($recipe.geometry).asan"
        & $export -Arguments @($cli, 'read-cci', $rom.FullName, $recipe.source) -Destination $archive
    }
    New-Item -ItemType Directory -Force -Path $deviceDir | Out-Null
    $texIndex = 0
    foreach ($tga in ($recipe.textures.PSObject.Properties | ForEach-Object { $_.Value } | Select-Object -Unique)) {
        $texId = "sc.device.$texIndex"
        $texRecipe = "$cache/$texId.asset.json"
        @{
            version = 1; game = 'sc'; kind = 'texture'; format = 'png'
            id = $texId; source = $recipe.source; parameters = @{ selector = $tga }
        } | ConvertTo-Json | Set-Content -Encoding ascii -LiteralPath $texRecipe
        dotnet $cli import-cci $rom.FullName $texRecipe $cache
        if ($LASTEXITCODE) { throw "Cannot import $tga." }
        $stem = [IO.Path]::GetFileNameWithoutExtension($tga)
        Copy-Item -Force -LiteralPath "$cache/$texId.png" -Destination "$deviceDir/$stem.png"
        $texIndex++
    }
    dotnet run --project Pipeline -- --sc-device $file.FullName $archive "$extracted.tmp"
    if ($LASTEXITCODE) { throw "Cannot extract $($recipe.geometry)." }
    Move-Item -Force -LiteralPath "$extracted.tmp" -Destination $extracted
    dotnet run --project Pipeline -- --devices
    if ($LASTEXITCODE) { throw "Cannot pack $name." }
    if (!(Test-Path -LiteralPath $output) -or !(Get-Item -LiteralPath $output).Length) { throw "Cannot build Devices/$name." }
    Set-Content -LiteralPath $stamp -Value "$key-$((Get-FileHash $output).Hash)"
    Write-Host "Built Devices/$name."
}
