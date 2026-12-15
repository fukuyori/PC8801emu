[CmdletBinding()]
param([string] $Sigma)

$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path -Parent $PSScriptRoot
if (-not $Sigma) { $Sigma = Join-Path $repositoryRoot '.work/sigma-fixed/bin/sigma.exe' }
$sigmaExecutable = (Get-Command -Name $Sigma -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
$expectedSigmaHash = '46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82'
if ((Get-FileHash -LiteralPath $sigmaExecutable -Algorithm SHA256).Hash -ne $expectedSigmaHash) {
    throw 'This private diagnostic requires the pinned Sigma 0.15.3 executable.'
}
$version = (& $sigmaExecutable --version | Out-String).Trim()
if ($LASTEXITCODE -ne 0 -or $version -ne '0.15.3') { throw 'Sigma version check failed.' }

$rom = Join-Path $repositoryRoot 'roms/pc80s31/disk.rom'
if ((Get-Item -LiteralPath $rom).Length -ne 2048) { throw 'The standard 2048-byte disk.rom is required.' }
if ((Get-FileHash -LiteralPath $rom -Algorithm SHA1).Hash -ne 'bb7103a0818850a039c67ff666a31ce49a8d516f') {
    throw 'This expected-state diagnostic is pinned to the standard unmodified PC80S31 ROM.'
}
$before = (Get-FileHash -LiteralPath $rom -Algorithm SHA256).Hash
$workDirectory = Join-Path $repositoryRoot '.work/sub-rom-boundary'
New-Item -ItemType Directory -Force -Path $workDirectory | Out-Null
$logPath = Join-Path $workDirectory 'initial-waits.log'
Push-Location -LiteralPath $repositoryRoot
try {
    $output = & $sigmaExecutable 'tests/disk/sub-rom-boundary-local.fs' 2>&1
    $exitCode = $LASTEXITCODE
    $output | Set-Content -LiteralPath $logPath -Encoding utf8
}
finally { Pop-Location }
$after = (Get-FileHash -LiteralPath $rom -Algorithm SHA256).Hash
if ($before -ne $after) { throw 'The private ROM file changed during the diagnostic.' }
$completion = @($output | Select-String -Pattern '^([0-9]+) checks, 0 failures\s*$')
$cases = @($output | Select-String -Pattern '^case host-control ')
if ($exitCode -ne 0 -or $completion.Count -ne 1 -or $cases.Count -ne 3) {
    throw "Private SUB ROM diagnostic failed or did not complete (exit $exitCode). Details: $logPath"
}
$checks = [int] $completion[0].Matches[0].Groups[1].Value
Write-Host "$checks local SUB ROM checks, 0 failures; three bounded initial waits; ROM SHA256 unchanged."
Write-Host "Private diagnostic log: $logPath"
