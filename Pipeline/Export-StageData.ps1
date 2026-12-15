#requires -Version 5.1
[CmdletBinding()]
param(
    [string] $Program = 'dotnet',
    [Parameter(Mandatory)] [string[]] $Arguments,
    [Parameter(Mandatory)] [string] $Destination
)

$ErrorActionPreference = 'Stop'
$info = [Diagnostics.ProcessStartInfo]::new()
$info.FileName = (Get-Command -Name $Program -CommandType Application | Select-Object -First 1).Source
$info.WorkingDirectory = $PWD.ProviderPath
$info.UseShellExecute = $false
$info.RedirectStandardOutput = $true
$info.CreateNoWindow = $true
if ($null -ne $info.ArgumentList) {
    foreach ($argument in $Arguments) { $info.ArgumentList.Add($argument) }
} else {
    # Windows PowerShell runs on .NET Framework, which only accepts a command line.
    $quoted = foreach ($argument in $Arguments) {
        if ($argument.Contains('"')) { throw 'Unexpected quote in stage argument.' }
        '"{0}"' -f ($argument -replace '(\\+)$', '$1$1')
    }
    $info.Arguments = $quoted -join ' '
}

$path = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destination)
$output = [IO.File]::Create($path)
try {
    $process = [Diagnostics.Process]::Start($info)
    try {
        $process.StandardOutput.BaseStream.CopyTo($output)
        $process.WaitForExit()
        if ($process.ExitCode -ne 0) { throw "Stage conversion failed with exit code $($process.ExitCode)." }
    } finally {
        $process.Dispose()
    }
} finally {
    $output.Dispose()
}
