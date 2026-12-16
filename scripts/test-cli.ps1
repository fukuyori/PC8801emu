[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $Sigma
)

$ErrorActionPreference = 'Stop'
$sigmaExecutable = (Get-Command -Name $Sigma -CommandType Application -ErrorAction Stop).Source
$repositoryRoot = Split-Path -Parent $PSScriptRoot

Push-Location -LiteralPath $repositoryRoot
$fixtureRoot = $null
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

    $workDirectory = Join-Path $repositoryRoot '.work'
    New-Item -ItemType Directory -Force -Path $workDirectory | Out-Null
    $fixtureRoot = Join-Path $workDirectory ("cli-rom-" + [guid]::NewGuid().ToString('N'))
    $images = @(
        @{ Path = 'pc8801mk2sr/mk2sr_n80.rom'; Size = 32768; Byte = 17 },
        @{ Path = 'pc8801mk2sr/mk2sr_n88.rom'; Size = 32768; Byte = 18 },
        @{ Path = 'pc8801mk2sr/mk2sr_n88_0.rom'; Size = 8192; Byte = 19 },
        @{ Path = 'pc8801mk2sr/n88_1.rom'; Size = 8192; Byte = 20 },
        @{ Path = 'pc8801mk2sr/n88_2.rom'; Size = 8192; Byte = 21 },
        @{ Path = 'pc8801mk2sr/n88_3.rom'; Size = 8192; Byte = 22 },
        @{ Path = 'pc8801mk2sr/kanji1.rom'; Size = 131072; Byte = 23 },
        @{ Path = 'pc80s31/disk.rom'; Size = 2048; Byte = 24 }
    )
    foreach ($variant in @('good', 'missing')) {
        foreach ($image in $images) {
            if ($variant -eq 'missing' -and $image.Path -eq 'pc80s31/disk.rom') { continue }
            $path = Join-Path (Join-Path $fixtureRoot $variant) $image.Path
            $directory = Split-Path -Parent $path
            New-Item -ItemType Directory -Force -Path $directory | Out-Null
            $bytes = [byte[]]::new($image.Size)
            for ($index = 0; $index -lt $bytes.Length; $index++) { $bytes[$index] = $image.Byte }
            [System.IO.File]::WriteAllBytes($path, $bytes)
        }
    }
    $romOutput = & $sigmaExecutable 'tests/cli/rom-setup.fs' (Join-Path $fixtureRoot 'good') (Join-Path $fixtureRoot 'missing') 2>&1
    $romExit = $LASTEXITCODE
    $romOutput | ForEach-Object { Write-Host $_ }
    if ($romExit -ne 0 -or -not ($romOutput -match '^\d+ CLI ROM setup checks, 0 failures\s*$')) {
        throw "CLI ROM startup integration failed or did not complete (exit $romExit)."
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
    if ($fixtureRoot) {
        $resolvedFixture = [System.IO.Path]::GetFullPath($fixtureRoot)
        $resolvedWork = [System.IO.Path]::GetFullPath((Join-Path $repositoryRoot '.work')) + [System.IO.Path]::DirectorySeparatorChar
        if (-not $resolvedFixture.StartsWith($resolvedWork, [System.StringComparison]::OrdinalIgnoreCase)) {
            throw "Refusing to remove fixture outside .work: $resolvedFixture"
        }
        Remove-Item -LiteralPath $resolvedFixture -Recurse -Force
    }
    Pop-Location
}
