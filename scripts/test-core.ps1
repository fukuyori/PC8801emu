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
        'tests/z80/context-ack.fs',
        'tests/z80/context-im0-io.fs',
        'tests/z80/context-run.fs',
        'tests/io/dispatch.fs'
    )
    foreach ($test in $tests) {
        Write-Host $test
        $output = & $sigmaExecutable $test 2>&1
        $exitCode = $LASTEXITCODE
        $output | ForEach-Object { Write-Host $_ }
        if ($exitCode -ne 0 -or -not ($output -match '^\d+ checks, 0 failures\s*$')) {
            throw "$test failed or did not complete (exit $exitCode)."
        }
    }
}
finally {
    Pop-Location
}
