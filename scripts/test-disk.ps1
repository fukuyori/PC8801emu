[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $Sigma,
    [string] $Python = 'python'
)

$ErrorActionPreference = 'Stop'
$sigmaExecutable = (Get-Command -Name $Sigma -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
$pythonExecutable = (Get-Command -Name $Python -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
$repositoryRoot = Split-Path -Parent $PSScriptRoot
$totalChecks = 0

function Invoke-CheckedTest {
    param([string] $Executable, [string[]] $Arguments, [string] $Label, [string] $Completion)
    Write-Host $Label
    $output = & $Executable @Arguments 2>&1
    $exitCode = $LASTEXITCODE
    $output | ForEach-Object { Write-Host $_ }
    $matches = @($output | Select-String -Pattern $Completion)
    # Sigma may report a Forth load error with native exit code zero.
    if ($exitCode -ne 0 -or $matches.Count -ne 1) {
        throw "$Label failed or did not complete (exit $exitCode)."
    }
    $script:totalChecks += [int] $matches[0].Matches[0].Groups[1].Value
}

Push-Location -LiteralPath $repositoryRoot
try {
    foreach ($kind in @('header', 'sectors', 'images', 'corrupt')) {
        $test = "tests/disk/d88-$kind.fs"
        $report = switch ($kind) {
            'header' { 'header' }
            'sectors' { 'sector' }
            'images' { 'image' }
            'corrupt' { 'corruption' }
        }
        $completion = '^([0-9]+) D88 ' + $report + ' checks, 0 failures\s*$'
        Invoke-CheckedTest $sigmaExecutable @($test) $test $completion
    }
    Invoke-CheckedTest $pythonExecutable @('scripts/make-zip-fixtures.py', '--sigma', $sigmaExecutable) 'ZIP container and D88 integration' '^([0-9]+) ZIP checks, 0 failures\s*$'
    Write-Host "$totalChecks disk checks, 0 failures"
}
finally {
    Pop-Location
}
