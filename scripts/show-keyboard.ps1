<#
.SYNOPSIS
Shows the bounded artificial PC-88 physical-key demo with fixed Sigma.
.DESCRIPTION
Uses explicit native display. Defaults to 1800 frames; X closes early. Captures
readiness, backend paint counters, cleanup, executable version and SHA256.
Reports the US profile, modifier source counts, and Kana/Caps latch transitions.
This runner does not prove physical input or presentation. No ROM or game files are used.
.PARAMETER CheckOnly
Prepares artificial matrix pixels without opening a window, reports mapped scans
and targets, and checks child-process logging. Frames and DelayMs do not run in this mode.
.PARAMETER LogPath
Evidence log, replaced on each invocation. Default: .work/keyboard-demo.log.
.EXAMPLE
pwsh -File scripts/show-keyboard.ps1 -Frames 1800 -DelayMs 16 -TimeoutSeconds 180
#>
[CmdletBinding()]
param(
    [string]$Sigma,
    [ValidateRange(1, 3600)][int]$Frames = 1800,
    [ValidateRange(0, 250)][int]$DelayMs = 16,
    [ValidateRange(1, 300)][int]$TimeoutSeconds = 180,
    [string]$LogPath,
    [switch]$CheckOnly
)
$ErrorActionPreference = 'Stop'
$repositoryRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
if (-not $Sigma) { $Sigma = Join-Path $repositoryRoot '.work/sigma-fixed/bin/sigma.exe' }
$sigmaPath = (Resolve-Path -LiteralPath $Sigma).Path
$demoPath = Join-Path $repositoryRoot 'examples/keyboard-demo.fs'
$version = (& $sigmaPath --version 2>&1 | Out-String).Trim()
if ($LASTEXITCODE -ne 0 -or $version -ne '0.15.3') { throw "Expected Sigma 0.15.3, got: $version" }
$sha256 = (Get-FileHash -LiteralPath $sigmaPath -Algorithm SHA256).Hash.ToLowerInvariant()
$expectedSha256 = '46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82'
if ($sha256 -cne $expectedSha256) { throw "Expected fixed Sigma SHA256 $expectedSha256, got: $sha256" }
if (-not $LogPath) { $LogPath = Join-Path $repositoryRoot ".work/keyboard-demo.log" }
if (-not [IO.Path]::IsPathRooted($LogPath)) { $LogPath = Join-Path $repositoryRoot $LogPath }
$logAbsolute = [IO.Path]::GetFullPath($LogPath)
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($logAbsolute)) | Out-Null
$writer = [IO.StreamWriter]::new($logAbsolute, $false, [Text.UTF8Encoding]::new($false))
$writer.AutoFlush = $true
$lines = [Collections.Generic.List[string]]::new()
function Write-DemoLog([string]$Line) {
    $writer.WriteLine($Line)
    $lines.Add($Line)
    Write-Output $Line
}
$process = [Diagnostics.Process]::new()
$process.StartInfo = [Diagnostics.ProcessStartInfo]::new()
$process.StartInfo.FileName = $sigmaPath
$process.StartInfo.WorkingDirectory = $repositoryRoot
$process.StartInfo.UseShellExecute = $false
$process.StartInfo.CreateNoWindow = $true
$process.StartInfo.RedirectStandardOutput = $true
$process.StartInfo.RedirectStandardError = $true
$process.StartInfo.StandardOutputEncoding = [Text.Encoding]::UTF8
$process.StartInfo.StandardErrorEncoding = [Text.Encoding]::UTF8
$process.StartInfo.ArgumentList.Add($demoPath)
$process.StartInfo.ArgumentList.Add('-e')
if ($CheckOnly) {
    $process.StartInfo.ArgumentList.Add('ALSO PC88-KEYBOARD-DEMO KD-PREPARE KD-DRAW ." KEY PREPARED window-open=" ALSO GRAPHICS WINDOW-OPEN? . PREVIOUS ." mapped=" KD-MAPPED . ." targets=" KD-TARGETS . CR BYE')
}
else { $process.StartInfo.ArgumentList.Add("ALSO PC88-KEYBOARD-DEMO $Frames $DelayMs KEYBOARD-DEMO BYE") }
$taskStopwatch = [Diagnostics.Stopwatch]::new()
$timedOut = $false
$processStarted = $false
try {
    Write-DemoLog "RUNNER START utc=$([DateTime]::UtcNow.ToString('o')) version=$version sha256=$sha256"
    Write-DemoLog "RUNNER SETTINGS frame-limit=$Frames delay-ms=$DelayMs timeout-seconds=$TimeoutSeconds check-only=$CheckOnly"
    if (-not $process.Start()) { throw 'Sigma did not start' }
    $processStarted = $true
    $taskStopwatch.Start()
    $stdout = $process.StandardOutput.ReadLineAsync()
    $stderr = $process.StandardError.ReadLineAsync()
    $stdoutDone = $false
    $stderrDone = $false
    while (-not $process.HasExited -or -not $stdoutDone -or -not $stderrDone) {
        if (-not $stdoutDone -and $stdout.IsCompleted) {
            $line = $stdout.GetAwaiter().GetResult()
            if ($null -eq $line) { $stdoutDone = $true }
            else { Write-DemoLog $line; $stdout = $process.StandardOutput.ReadLineAsync() }
        }
        if (-not $stderrDone -and $stderr.IsCompleted) {
            $line = $stderr.GetAwaiter().GetResult()
            if ($null -eq $line) { $stderrDone = $true }
            else { Write-DemoLog "STDERR $line"; $stderr = $process.StandardError.ReadLineAsync() }
        }
        if (-not $process.HasExited -and $taskStopwatch.Elapsed.TotalSeconds -ge $TimeoutSeconds) {
            $timedOut = $true
            Write-DemoLog 'RUNNER TIMEOUT killing process; Forth cleanup not confirmed'
            $process.Kill($true)
            if (-not $process.WaitForExit(5000)) { throw 'Sigma did not exit after timeout' }
        }
        if (-not $stdoutDone -or -not $stderrDone) { Start-Sleep -Milliseconds 20 }
    }
    $process.WaitForExit()
    Write-DemoLog "RUNNER EXIT code=$($process.ExitCode) elapsed-ms=$($taskStopwatch.ElapsedMilliseconds)"
    $ready = @($lines | Where-Object { $_ -match '^KEY READY ' }).Count -gt 0
    $done = @($lines | Where-Object { $_ -match '^KEY DONE reason=(limit|closed) ' }).Count -gt 0
    $clean = @($lines | Where-Object { $_ -match '^KEY CLEANUP owner=0 binding=0 open=0 cleanup-error=0' }).Count -gt 0
    $failure = @($lines | Where-Object { $_ -match 'KEY FAILED|STACK UNDER FLOW|SEARCH ORDER OVER FLOW|ERROR #| \?$|^STDERR ' }).Count -gt 0
    if ($CheckOnly) {
        $prepared = @($lines | Where-Object { $_ -match "^KEY PREPARED window-open=0" }).Count -gt 0
        $ready = $prepared
        $done = $prepared
        $clean = $prepared
    }
    if ($timedOut -or $process.ExitCode -ne 0 -or -not $ready -or -not $done -or -not $clean -or $failure) {
        throw "Demo failed or incomplete; inspect $logAbsolute"
    }
    Write-DemoLog "RUNNER COMPLETE log=$logAbsolute physical-key-input=not-verified"
}
finally {
    if ($processStarted -and -not $process.HasExited) {
        $process.Kill($true)
        $process.WaitForExit(5000) | Out-Null
    }
    $process.Dispose()
    $writer.Dispose()
}
