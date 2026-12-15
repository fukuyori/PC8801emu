[CmdletBinding()]
param([Parameter(Mandatory)][string] $Sigma)
$ErrorActionPreference = 'Stop'
$sigmaExecutable = (Get-Command -Name $Sigma -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
$repositoryRoot = Split-Path -Parent $PSScriptRoot
$totalChecks = 0
Push-Location -LiteralPath $repositoryRoot
try {
    Write-Host ('Sigma ' + (& $sigmaExecutable --version))
    foreach ($name in @('conversion', 'scheduler', 'events', 'notifications', 'control', 'headless', 'reproducibility')) {
        $test = "tests/time/$name.fs"
        Write-Host $test
        $output = & $sigmaExecutable $test 2>&1
        $exitCode = $LASTEXITCODE
        $output | ForEach-Object { Write-Host $_ }
        $completion = @($output | Select-String '^([0-9]+) checks, 0 failures\s*$')
        if ($exitCode -ne 0 -or $completion.Count -ne 1) {
            throw "$test failed or did not complete (exit $exitCode)."
        }
        $totalChecks += [int] $completion[0].Matches[0].Groups[1].Value
    }
    Write-Host "$totalChecks time checks, 0 failures"
}
finally { Pop-Location }
