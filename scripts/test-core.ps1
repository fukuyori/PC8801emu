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
    & $sigmaExecutable 'tests/z80/run.fs'
    if ($LASTEXITCODE -ne 0) {
        throw "Z80 regression tests failed with exit code $LASTEXITCODE."
    }
}
finally {
    Pop-Location
}
