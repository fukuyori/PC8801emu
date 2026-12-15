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
    $tests = @(
        'tests/z80/run.fs',
        'tests/z80/context-layout.fs',
        'tests/z80/context-scalars.fs',
        'tests/z80/context-pages.fs',
        'tests/z80/context-select.fs',
        'tests/z80/context-instructions.fs',
        'tests/z80/context-interrupts.fs',
        'tests/z80/context-im0-io.fs',
        'tests/z80/context-run.fs'
    )
    foreach ($test in $tests) {
        Write-Host $test
        & $sigmaExecutable $test
        if ($LASTEXITCODE -ne 0) {
            throw "$test failed with exit code $LASTEXITCODE."
        }
    }
}
finally {
    Pop-Location
}
