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
    $raceDefs = @(
        @{ Key = 'human'; Label = 'Human'; Slice = 'schema=bastionduel.production.human.v1 buildings=17' },
        @{ Key = 'nightelf'; Label = 'NightElf'; Slice = 'schema=bastionduel.production.race.v1 buildings=13' },
        @{ Key = 'mech'; Label = 'Mech'; Slice = 'schema=bastionduel.production.race.v1 buildings=17' },
        @{ Key = 'orc'; Label = 'Orc'; Slice = 'schema=bastionduel.production.race.v1 buildings=13' },
        @{ Key = 'north'; Label = 'North'; Slice = 'schema=bastionduel.production.race.v1 buildings=19' },
        @{ Key = 'elf'; Label = 'Elf'; Slice = 'schema=bastionduel.production.race.v1 buildings=16' },
        @{ Key = 'naga'; Label = 'Naga'; Slice = 'schema=bastionduel.production.race.v1 buildings=16' },
        @{ Key = 'chaos'; Label = 'Chaos'; Slice = 'schema=bastionduel.production.race.v1 buildings=16' },
        @{ Key = 'undead'; Label = 'Undead'; Slice = 'schema=bastionduel.production.race.v1 buildings=16' },
        @{ Key = 'fallen'; Label = 'Fallen'; Slice = 'schema=bastionduel.production.race.v1 buildings=16' }
    )
    $raceCases = @(
        foreach ($p in $raceDefs) {
            foreach ($e in $raceDefs) {
                @{ Label = "$($p.Label) vs $($e.Label)"; Player = $p.Key; Enemy = $e.Key; Slice = $p.Slice }
            }
        }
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
