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

    $headlessOutput = & $sigmaExecutable 'tests/cli/headless-run.fs' 2>&1
    $headlessExit = $LASTEXITCODE
    $headlessOutput | ForEach-Object { Write-Host $_ }
    if ($headlessExit -ne 0 -or -not ($headlessOutput -match '^\d+ checks, 0 failures\s*$')) {
        throw "Headless runner tests failed or did not complete (exit $headlessExit)."
    }

    $runOutput = & $sigmaExecutable 'tests/cli/run.fs' 2>&1
    $runExit = $LASTEXITCODE
    $runOutput | ForEach-Object { Write-Host $_ }
    if ($runExit -ne 0 -or -not ($runOutput -match '^\d+ checks, 0 failures\s*$')) {
        throw "CLI headless diagnostics tests failed or did not complete (exit $runExit)."
    }
    $runText = $runOutput -join [Environment]::NewLine
    foreach ($diagnostic in @(
        'ERROR code=-4567\s+CPU=MAIN PC=6\s+CYCLES=29\s+TIME_NS=\d+',
        'IO CPU=MAIN PC=2\s+CYCLES=7\s+IN PORT=65312\s+VALUE=165',
        'IO CPU=MAIN PC=4\s+CYCLES=18\s+OUT PORT=42273\s+VALUE=165'
    )) {
        if ($runText -notmatch $diagnostic) { throw "Headless diagnostics output is missing pattern: $diagnostic" }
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

    $binaryPath = Join-Path $fixtureRoot 'pattern.bin'
    $binaryBytes = [byte[]]::new(257)
    for ($index = 0; $index -lt $binaryBytes.Length; $index++) { $binaryBytes[$index] = [byte](($index * 37) -band 0xff) }
    [System.IO.File]::WriteAllBytes($binaryPath, $binaryBytes)
    $oneBytePath = Join-Path $fixtureRoot 'single-byte.bin'
    [System.IO.File]::WriteAllBytes($oneBytePath, [byte[]]@(0xA7))
    $emptyBinaryPath = Join-Path $fixtureRoot 'empty.bin'
    [System.IO.File]::WriteAllBytes($emptyBinaryPath, [byte[]]::new(0))
    $missingBinaryPath = Join-Path $fixtureRoot 'missing.bin'
    $binarySourcePaths = @($binaryPath, $oneBytePath, $emptyBinaryPath)
    $binaryHashesBefore = @($binarySourcePaths | ForEach-Object { (Get-FileHash -LiteralPath $_ -Algorithm SHA256).Hash })
    $binaryOutput = & $sigmaExecutable 'tests/cli/load-bin.fs' (Join-Path $fixtureRoot 'good') $binaryPath $oneBytePath $emptyBinaryPath $missingBinaryPath 2>&1
    $binaryExit = $LASTEXITCODE
    $binaryOutput | ForEach-Object { Write-Host $_ }
    if ($binaryExit -ne 0 -or -not ($binaryOutput -match '^\d+ CLI binary load checks, 0 failures\s*$')) {
        throw "CLI binary loading tests failed or did not complete (exit $binaryExit)."
    }
    $binaryHashesAfter = @($binarySourcePaths | ForEach-Object { (Get-FileHash -LiteralPath $_ -Algorithm SHA256).Hash })
    if (Compare-Object -ReferenceObject $binaryHashesBefore -DifferenceObject $binaryHashesAfter) {
        throw 'A binary source file changed during loading.'
    }

    $validD88 = [byte[]]::new(832)
    $validD88[28] = [byte](832 -band 0xff)
    $validD88[29] = [byte](832 -shr 8)
    $validD88[32] = [byte](688 -band 0xff)
    $validD88[33] = [byte](688 -shr 8)
    $validD88[690] = 1
    $validD88[692] = 1
    $validD88[702] = 128
    for ($index = 704; $index -lt $validD88.Length; $index++) { $validD88[$index] = 0x5A }
    $validD88Path = Join-Path $fixtureRoot 'single.d88'
    [System.IO.File]::WriteAllBytes($validD88Path, $validD88)

    $badD88 = [byte[]]$validD88.Clone()
    $badD88[32] = [byte](687 -band 0xff)
    $badD88[33] = [byte](687 -shr 8)
    $badD88Path = Join-Path $fixtureRoot 'bad-offset.d88'
    [System.IO.File]::WriteAllBytes($badD88Path, $badD88)
    $protectedD88 = [byte[]]$validD88.Clone()
    $protectedD88[26] = 0x10
    $protectedD88Path = Join-Path $fixtureRoot 'protected.d88'
    [System.IO.File]::WriteAllBytes($protectedD88Path, $protectedD88)

    $multiD88 = [byte[]]::new($validD88.Length * 2)
    [System.Array]::Copy($validD88, 0, $multiD88, 0, $validD88.Length)
    [System.Array]::Copy($validD88, 0, $multiD88, $validD88.Length, $validD88.Length)
    $multiD88Path = Join-Path $fixtureRoot 'multi.d88'
    [System.IO.File]::WriteAllBytes($multiD88Path, $multiD88)
    $oversizedD88Path = Join-Path $fixtureRoot 'oversized.d88'
    $oversizedStream = [System.IO.File]::Open($oversizedD88Path, [System.IO.FileMode]::CreateNew, [System.IO.FileAccess]::Write)
    try { $oversizedStream.SetLength(8MB + 1) } finally { $oversizedStream.Dispose() }
    $validHashBefore = (Get-FileHash -LiteralPath $validD88Path -Algorithm SHA256).Hash
    $missingD88Path = Join-Path $fixtureRoot 'absent.d88'
    $diskOutput = & $sigmaExecutable 'tests/cli/disk-d88.fs' $validD88Path $badD88Path $multiD88Path $missingD88Path $oversizedD88Path 2>&1
    $diskExit = $LASTEXITCODE
    $diskOutput | ForEach-Object { Write-Host $_ }
    if ($diskExit -ne 0 -or -not ($diskOutput -match '^\d+ CLI D88 checks, 0 failures\s*$')) {
        throw "CLI D88 loading tests failed or did not complete (exit $diskExit)."
    }
    $validHashAfter = (Get-FileHash -LiteralPath $validD88Path -Algorithm SHA256).Hash
    if ($validHashBefore -ne $validHashAfter) { throw 'D88 source file changed during loading.' }

    Add-Type -AssemblyName System.IO.Compression
    function Write-ZipFixture([string] $Path, [hashtable] $Entries) {
        $stream = [System.IO.File]::Open($Path, [System.IO.FileMode]::CreateNew, [System.IO.FileAccess]::ReadWrite)
        try {
            $archive = [System.IO.Compression.ZipArchive]::new($stream, [System.IO.Compression.ZipArchiveMode]::Create, $false)
            try {
                foreach ($entryName in $Entries.Keys) {
                    $entry = $archive.CreateEntry($entryName, [System.IO.Compression.CompressionLevel]::NoCompression)
                    $entryStream = $entry.Open()
                    try { $entryStream.Write($Entries[$entryName], 0, $Entries[$entryName].Length) }
                    finally { $entryStream.Dispose() }
                }
            }
            finally { $archive.Dispose() }
        }
        finally { $stream.Dispose() }
    }
    $markedD88 = [byte[]]$validD88.Clone()
    $markedD88[704] = 0x5B
    $zipPaths = @(
        (Join-Path $fixtureRoot 'single.zip'),
        (Join-Path $fixtureRoot 'multiple.zip'),
        (Join-Path $fixtureRoot 'none.zip'),
        (Join-Path $fixtureRoot 'bundle.zip'),
        (Join-Path $fixtureRoot 'bad.zip')
    )
    Write-ZipFixture $zipPaths[0] @{ 'solo.d88' = $validD88 }
    Write-ZipFixture $zipPaths[1] @{ 'a.d88' = $validD88; 'dir/B.D88' = $markedD88; 'readme.txt' = [byte[]]@(65) }
    Write-ZipFixture $zipPaths[2] @{ 'readme.txt' = [byte[]]@(65) }
    Write-ZipFixture $zipPaths[3] @{ 'bundle.d88' = $multiD88 }
    Write-ZipFixture $zipPaths[4] @{ 'bad.d88' = $badD88 }
    $zipHashesBefore = @($zipPaths | ForEach-Object { (Get-FileHash -LiteralPath $_ -Algorithm SHA256).Hash })
    $zipOutput = & $sigmaExecutable 'tests/cli/disk-zip.fs' @zipPaths 2>&1
    $zipExit = $LASTEXITCODE
    $zipOutput | ForEach-Object { Write-Host $_ }
    if ($zipExit -ne 0 -or -not ($zipOutput -match '^\d+ CLI ZIP checks, 0 failures\s*$')) {
        throw "CLI ZIP loading tests failed or did not complete (exit $zipExit)."
    }
    $zipHashesAfter = @($zipPaths | ForEach-Object { (Get-FileHash -LiteralPath $_ -Algorithm SHA256).Hash })
    if (Compare-Object -ReferenceObject $zipHashesBefore -DifferenceObject $zipHashesAfter) {
        throw 'A ZIP source file changed during loading.'
    }
    $setupSourcePaths = @($validD88Path, $protectedD88Path, $zipPaths[1])
    $setupHashesBefore = @($setupSourcePaths | ForEach-Object {
        (Get-FileHash -LiteralPath $_ -Algorithm SHA256).Hash
    })
    $setupOutput = & $sigmaExecutable 'tests/cli/disk-setup.fs' $validD88Path $zipPaths[1] $protectedD88Path 2>&1
    $setupExit = $LASTEXITCODE
    $setupOutput | ForEach-Object { Write-Host $_ }
    if ($setupExit -ne 0 -or -not ($setupOutput -match '^\d+ CLI disk setup checks, 0 failures\s*$')) {
        throw "CLI disk-to-FDC setup tests failed or did not complete (exit $setupExit)."
    }
    $setupHashesAfter = @($setupSourcePaths | ForEach-Object {
        (Get-FileHash -LiteralPath $_ -Algorithm SHA256).Hash
    })
    if (Compare-Object -ReferenceObject $setupHashesBefore -DifferenceObject $setupHashesAfter) {
        throw 'A D88 or ZIP source file changed during CLI/FDC setup.'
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
