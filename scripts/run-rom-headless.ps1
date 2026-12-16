[CmdletBinding()]
param(
    [string] $Sigma = 'sigma',
    [string] $RomDir = 'roms'
)

$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path -Parent $PSScriptRoot
$sigmaExecutable = (Get-Command -Name $Sigma -CommandType Application -ErrorAction Stop).Source
$romPath = if ([IO.Path]::IsPathRooted($RomDir)) {
    $RomDir
}
else {
    Join-Path $repositoryRoot $RomDir
}
$romRoot = (Resolve-Path -LiteralPath $romPath).Path
$romFiles = @(
    'pc8801mk2sr/mk2sr_n80.rom',
    'pc8801mk2sr/mk2sr_n88.rom',
    'pc8801mk2sr/mk2sr_n88_0.rom',
    'pc8801mk2sr/n88_1.rom',
    'pc8801mk2sr/n88_2.rom',
    'pc8801mk2sr/n88_3.rom',
    'pc8801mk2sr/kanji1.rom',
    'pc80s31/disk.rom'
)

function Get-RomHashes {
    param([string] $Root)
    foreach ($relativePath in $romFiles) {
        $path = Join-Path $Root ($relativePath -replace '/', [IO.Path]::DirectorySeparatorChar)
        Get-FileHash -LiteralPath $path -Algorithm SHA256
    }
}

$outputDirectory = Join-Path $repositoryRoot '.work/rom-headless'
New-Item -ItemType Directory -Force -Path $outputDirectory | Out-Null
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$logPath = Join-Path $outputDirectory "$stamp.log"
$manifestPath = Join-Path $outputDirectory "$stamp.sha256"
$before = @(Get-RomHashes -Root $romRoot)

Push-Location -LiteralPath $repositoryRoot
try {
    $output = & $sigmaExecutable 'tests/roms/headless-run.fs' $romRoot 2>&1
    $exitCode = $LASTEXITCODE
    $output | ForEach-Object { "$_" } | Set-Content -LiteralPath $logPath -Encoding utf8
}
finally {
    Pop-Location
}

$after = @(Get-RomHashes -Root $romRoot)
$beforeHashes = @($before | ForEach-Object { $_.Hash })
$afterHashes = @($after | ForEach-Object { $_.Hash })
if ($beforeHashes.Count -ne $afterHashes.Count -or
    (Compare-Object -ReferenceObject $beforeHashes -DifferenceObject $afterHashes)) {
    throw 'ROM SHA-256 changed during the headless run.'
}

for ($index = 0; $index -lt $romFiles.Count; $index++) {
    '{0}  {1}' -f $before[$index].Hash, $romFiles[$index] |
        Add-Content -LiteralPath $manifestPath -Encoding ascii
}

$output | ForEach-Object { Write-Host $_ }
Write-Host "Log: $logPath"
Write-Host "ROM hashes: $manifestPath"

if ($exitCode -ne 0) {
    throw "Sigma headless ROM run failed with exit code $exitCode."
}
if (-not (($output -join [Environment]::NewLine) -match 'RESULT=0')) {
    throw 'The bounded run did not complete normally; inspect the log.'
}
