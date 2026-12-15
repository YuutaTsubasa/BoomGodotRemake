[CmdletBinding()]
param(
    [string] $Godot,
    [switch] $Editor,
    [switch] $Smoke,
    [switch] $NoMedia,
    [switch] $Mute
)

$ErrorActionPreference = 'Stop'

function Invoke-BoomStep {
    param([string] $Program, [string[]] $Arguments)
    & $Program @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "$Program exited with code $LASTEXITCODE"
    }
}

Push-Location $PSScriptRoot
try {
    if (-not $Godot) {
        $bundle = 'Godot_v4.8-stable_mono_win64'
        $Godot = ".tools/$bundle/${bundle}_console.exe"
        if (!(Test-Path -LiteralPath $Godot) -and (Test-Path -LiteralPath "$bundle.zip")) {
            Expand-Archive -LiteralPath "$bundle.zip" -DestinationPath .tools
        }
    }
    if (!(Test-Path -LiteralPath $Godot -PathType Leaf)) {
        throw 'Pass -Godot with a path to the Godot 4.8 .NET executable.'
    }
    & ./Pipeline/Prepare-Fonts.ps1
    if (!$NoMedia) {
        Invoke-BoomStep dotnet @('run', '--project', 'Pipeline')
        & ./Prepare-Stages.ps1
    }
    Invoke-BoomStep dotnet @('build', 'Game', '-m:4')
    $project = @('--path', 'Game')
    if ($Smoke -or $Mute) { $project += @('--audio-driver', 'Dummy') }
    $flags = @()
    if ($NoMedia) { $flags += '--no-media' }
    if ($Smoke) {
        Invoke-BoomStep $Godot ($project + @('--headless', '--import'))
        Invoke-BoomStep $Godot ($project + @('--headless', '--', '--smoke') + $flags)
    } elseif ($Editor) {
        Invoke-BoomStep $Godot ($project + @('--editor'))
    } else {
        Invoke-BoomStep $Godot ($project + @('--headless', '--import'))
        Invoke-BoomStep $Godot ($project + @('--') + $flags)
    }
} finally {
    Pop-Location
}
