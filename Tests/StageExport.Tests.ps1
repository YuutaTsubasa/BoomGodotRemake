#requires -Version 5.1
$ErrorActionPreference = 'Stop'
$export = Join-Path $PSScriptRoot '../Pipeline/Export-StageData.ps1'
$shell = (Get-Process -Id $PID).Path
$file = [IO.Path]::GetTempFileName()
try {
    $expected = [byte[]](0..255)
    $emit = '[Console]::OpenStandardOutput().Write([byte[]](0..255), 0, 256)'
    $arguments = @('-NoProfile', '-NonInteractive', '-Command', $emit)
    & $export -Program $shell -Arguments $arguments -Destination $file
    $actual = [IO.File]::ReadAllBytes($file)
    if ([Convert]::ToBase64String($actual) -cne [Convert]::ToBase64String($expected)) {
        throw 'The stage exporter changed the binary payload.'
    }

    $failed = $false
    try {
        & $export -Program $shell -Arguments @('-NoProfile', '-Command', 'exit 17') -Destination $file
    } catch {
        $failed = $_.Exception.Message -match 'exit code 17'
    }
    if (!$failed) { throw 'A failed conversion must propagate its exit code.' }
    Write-Host "Stage export passed on PowerShell $($PSVersionTable.PSVersion)."
} finally {
    [IO.File]::Delete($file)
}
