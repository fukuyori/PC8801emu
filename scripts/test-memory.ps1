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
        'tests/memory/initial.fs',
        'tests/memory/ram-mode.fs',
        'tests/memory/rom-banks.fs',
        'tests/memory/window.fs',
        'tests/memory/video-ram.fs',
        'tests/memory/dual-cpu.fs'
    )
    foreach ($test in $tests) {
        Write-Host $test
        $output = & $sigmaExecutable $test 2>&1
        $exitCode = $LASTEXITCODE
        $output | ForEach-Object { Write-Host $_ }
        # Sigma can report a Forth load error while exiting zero. Require the
        # test's completion line as well as the native process exit code.
        if ($exitCode -ne 0 -or -not ($output -match '^\d+ checks, 0 failures\s*$')) {
            throw "$test failed or did not complete (exit $exitCode)."
        }
    }
}
finally {
    Pop-Location
}
