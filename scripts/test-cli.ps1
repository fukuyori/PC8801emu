[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $Sigma
)

$ErrorActionPreference = 'Stop'
$sigmaExecutable = (Get-Command -Name $Sigma -CommandType Application -ErrorAction Stop).Source
$repositoryRoot = Split-Path -Parent $PSScriptRoot

Push-Location -LiteralPath $repositoryRoot
try {
    $unitOutput = & $sigmaExecutable 'tests/cli/arguments.fs' 2>&1
    $unitExit = $LASTEXITCODE
    $unitOutput | ForEach-Object { Write-Host $_ }
    if ($unitExit -ne 0 -or -not ($unitOutput -match '^\d+ checks, 0 failures\s*$')) {
        throw "CLI argument tests failed or did not complete (exit $unitExit)."
    }

    $helpOutput = & $sigmaExecutable 'tests/cli/argv-probe.fs' '--help' 2>&1
    $helpExit = $LASTEXITCODE
    $helpOutput | ForEach-Object { Write-Host $_ }
    if ($helpExit -ne 0) { throw "--help failed (exit $helpExit)." }
    $helpText = $helpOutput -join "`n"
    foreach ($option in @('--rom-dir PATH', '--mode n|v1s|v1h|v2', '--disk1 PATH', '--disk2 PATH',
                          '--disk1-entry NAME', '--disk2-entry NAME', '--write', '--load-bin PATH',
                          '--load-address ADDRESS', '--headless', '--help')) {
        if (-not $helpText.Contains($option)) { throw "--help is missing $option." }
    }

    foreach ($arguments in @(
        @('--mode', 'invalid'),
        @('--disk1'),
        @('--load-bin', 'demo.bin', '--load-address', '$10000'),
        @('--unknown')
    )) {
        $output = & $sigmaExecutable 'tests/cli/argv-probe.fs' @arguments 2>&1
        $exitCode = $LASTEXITCODE
        if ($exitCode -eq 0) {
            $output | ForEach-Object { Write-Host $_ }
            throw "Invalid CLI invocation succeeded: $($arguments -join ' ')."
        }
        Write-Host "Rejected: $($arguments -join ' ') (exit $exitCode)"
    }
}
finally {
    Pop-Location
}
