[CmdletBinding()]
param(
    [switch]$SkipTests
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'env.ps1')

$projectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path

if (-not $env:GODOT_EXE -or -not (Test-Path -LiteralPath $env:GODOT_EXE)) {
    throw 'GODOT_EXE is not set. Run: . .\tools\env.ps1'
}

Push-Location $projectRoot
try {
    if (-not $SkipTests) {
        Write-Host '[1/3] dotnet test (BastionCore.Tests)'
        & dotnet test 'tests/BastionCore.Tests/BastionCore.Tests.csproj' --nologo -v minimal
        if ($LASTEXITCODE -ne 0) {
            throw "Core tests failed with exit code $LASTEXITCODE"
        }
    }

    Write-Host '[2/3] dotnet build (BastionDuel)'
    & dotnet build 'BastionDuel.csproj' --nologo -v minimal
    if ($LASTEXITCODE -ne 0) {
        throw "Godot project build failed with exit code $LASTEXITCODE"
    }

    Write-Host '[3/3] Godot headless smoke'
    $smokeLog = & $env:GODOT_EXE --headless --path $projectRoot --quit-after 10 -- --smoke 2>&1 | Out-String
    $smokeExit = $LASTEXITCODE
    Write-Host ($smokeLog.Trim())

    if ($smokeExit -ne 0) {
        throw "Godot smoke failed with exit code $smokeExit"
    }

    if ($smokeLog -notmatch '\[BastionDuel\] bootstrap ok') {
        throw 'Godot smoke did not print the bootstrap marker.'
    }

    if ($smokeLog -notmatch 'ticks=25 siege_fort=1\.60') {
        throw 'Godot smoke did not exercise the BastionCore rules.'
    }

    if ($smokeLog -notmatch '\[BastionDuel\] slice loaded') {
        throw 'Godot smoke did not print the data slice marker.'
    }

    if ($smokeLog -match 'SCRIPT ERROR') {
        throw 'Godot smoke reported a script error.'
    }

    Write-Host '[race smoke] Godot headless smoke (M1-M3)'
    $raceCases = @(
        @{ Label = 'NightElf vs Human'; Player = 'nightelf'; Enemy = 'human'; Slice = 'schema=bastionduel.production.race.v1 buildings=13' },
        @{ Label = 'Human vs NightElf'; Player = 'human'; Enemy = 'nightelf'; Slice = 'schema=bastionduel.production.human.v1 buildings=17' },
        @{ Label = 'NightElf vs NightElf'; Player = 'nightelf'; Enemy = 'nightelf'; Slice = 'schema=bastionduel.production.race.v1 buildings=13' },
        @{ Label = 'Mech vs Mech'; Player = 'mech'; Enemy = 'mech'; Slice = 'schema=bastionduel.production.race.v1 buildings=17' },
        @{ Label = 'Mech vs Human'; Player = 'mech'; Enemy = 'human'; Slice = 'schema=bastionduel.production.race.v1 buildings=17' },
        @{ Label = 'Human vs Mech'; Player = 'human'; Enemy = 'mech'; Slice = 'schema=bastionduel.production.human.v1 buildings=17' },
        @{ Label = 'Mech vs NightElf'; Player = 'mech'; Enemy = 'nightelf'; Slice = 'schema=bastionduel.production.race.v1 buildings=17' },
        @{ Label = 'NightElf vs Mech'; Player = 'nightelf'; Enemy = 'mech'; Slice = 'schema=bastionduel.production.race.v1 buildings=13' },
        @{ Label = 'Orc vs Orc'; Player = 'orc'; Enemy = 'orc'; Slice = 'schema=bastionduel.production.race.v1 buildings=13' },
        @{ Label = 'Orc vs Human'; Player = 'orc'; Enemy = 'human'; Slice = 'schema=bastionduel.production.race.v1 buildings=13' },
        @{ Label = 'Human vs Orc'; Player = 'human'; Enemy = 'orc'; Slice = 'schema=bastionduel.production.human.v1 buildings=17' },
        @{ Label = 'Orc vs NightElf'; Player = 'orc'; Enemy = 'nightelf'; Slice = 'schema=bastionduel.production.race.v1 buildings=13' },
        @{ Label = 'NightElf vs Orc'; Player = 'nightelf'; Enemy = 'orc'; Slice = 'schema=bastionduel.production.race.v1 buildings=13' },
        @{ Label = 'Orc vs Mech'; Player = 'orc'; Enemy = 'mech'; Slice = 'schema=bastionduel.production.race.v1 buildings=13' },
        @{ Label = 'Mech vs Orc'; Player = 'mech'; Enemy = 'orc'; Slice = 'schema=bastionduel.production.race.v1 buildings=17' },
        @{ Label = 'North vs North'; Player = 'north'; Enemy = 'north'; Slice = 'schema=bastionduel.production.race.v1 buildings=19' },
        @{ Label = 'North vs Human'; Player = 'north'; Enemy = 'human'; Slice = 'schema=bastionduel.production.race.v1 buildings=19' },
        @{ Label = 'Human vs North'; Player = 'human'; Enemy = 'north'; Slice = 'schema=bastionduel.production.human.v1 buildings=17' },
        @{ Label = 'North vs NightElf'; Player = 'north'; Enemy = 'nightelf'; Slice = 'schema=bastionduel.production.race.v1 buildings=19' },
        @{ Label = 'NightElf vs North'; Player = 'nightelf'; Enemy = 'north'; Slice = 'schema=bastionduel.production.race.v1 buildings=13' },
        @{ Label = 'North vs Mech'; Player = 'north'; Enemy = 'mech'; Slice = 'schema=bastionduel.production.race.v1 buildings=19' },
        @{ Label = 'Mech vs North'; Player = 'mech'; Enemy = 'north'; Slice = 'schema=bastionduel.production.race.v1 buildings=17' },
        @{ Label = 'North vs Orc'; Player = 'north'; Enemy = 'orc'; Slice = 'schema=bastionduel.production.race.v1 buildings=19' },
        @{ Label = 'Orc vs North'; Player = 'orc'; Enemy = 'north'; Slice = 'schema=bastionduel.production.race.v1 buildings=13' },
        @{ Label = 'Elf vs Elf'; Player = 'elf'; Enemy = 'elf'; Slice = 'schema=bastionduel.production.race.v1 buildings=16' },
        @{ Label = 'Elf vs Human'; Player = 'elf'; Enemy = 'human'; Slice = 'schema=bastionduel.production.race.v1 buildings=16' },
        @{ Label = 'Human vs Elf'; Player = 'human'; Enemy = 'elf'; Slice = 'schema=bastionduel.production.human.v1 buildings=17' },
        @{ Label = 'Elf vs NightElf'; Player = 'elf'; Enemy = 'nightelf'; Slice = 'schema=bastionduel.production.race.v1 buildings=16' },
        @{ Label = 'NightElf vs Elf'; Player = 'nightelf'; Enemy = 'elf'; Slice = 'schema=bastionduel.production.race.v1 buildings=13' },
        @{ Label = 'Elf vs Mech'; Player = 'elf'; Enemy = 'mech'; Slice = 'schema=bastionduel.production.race.v1 buildings=16' },
        @{ Label = 'Mech vs Elf'; Player = 'mech'; Enemy = 'elf'; Slice = 'schema=bastionduel.production.race.v1 buildings=17' },
        @{ Label = 'Elf vs Orc'; Player = 'elf'; Enemy = 'orc'; Slice = 'schema=bastionduel.production.race.v1 buildings=16' },
        @{ Label = 'Orc vs Elf'; Player = 'orc'; Enemy = 'elf'; Slice = 'schema=bastionduel.production.race.v1 buildings=13' },
        @{ Label = 'Elf vs North'; Player = 'elf'; Enemy = 'north'; Slice = 'schema=bastionduel.production.race.v1 buildings=16' },
        @{ Label = 'North vs Elf'; Player = 'north'; Enemy = 'elf'; Slice = 'schema=bastionduel.production.race.v1 buildings=19' }
    )
    foreach ($case in $raceCases) {
        $raceLog = & $env:GODOT_EXE --headless --path $projectRoot --quit-after 10 -- --smoke "--player-race=$($case.Player)" "--enemy-race=$($case.Enemy)" 2>&1 | Out-String
        $raceExit = $LASTEXITCODE
        if ($raceExit -ne 0) {
            throw "Godot race smoke failed for $($case.Label) with exit code $raceExit"
        }
        if ($raceLog -notmatch [regex]::Escape($case.Slice)) {
            throw "Godot race smoke for $($case.Label) did not load the expected slice."
        }
        if ($raceLog -match 'SCRIPT ERROR') {
            throw "Godot race smoke for $($case.Label) reported a script error."
        }
        Write-Host "  race smoke ok: $($case.Label)"
    }

    Write-Host 'VERIFY OK'
}
finally {
    Pop-Location
}
