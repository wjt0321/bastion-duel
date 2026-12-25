[CmdletBinding()]
param()

# Windows x64 release export for BastionDuel.
#   . .\tools\env.ps1
#   .\tools\export.ps1
#
# Design notes:
# - This machine's Godot 4.8.0 .NET editor crashes in --headless --import, so
#   the export is deliberately run through the normal (non-headless) CLI. A
#   window may flash briefly while Godot exports; the script waits for exit.
# - The game reads its JSON data through System.IO (BastionCore has no Godot
#   dependency), so the runtime data files are copied next to the exported
#   executable after Godot finishes. They are game data, not source files.
# - export/builds/ is ignored by git; never commit the export directory.

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'env.ps1')

$projectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$presetName = 'Windows Desktop'
$presetFile = Join-Path $projectRoot 'export_presets.cfg'
$outputRelative = 'export/builds/win-x64/BastionDuel.exe'
$outputDirRelative = 'export/builds/win-x64'

Push-Location $projectRoot
try {
    if (-not $env:GODOT_EXE -or -not (Test-Path -LiteralPath $env:GODOT_EXE)) {
        throw 'GODOT_EXE is not set. Run: . .\tools\env.ps1'
    }

    Write-Host '[1/6] Windows x64 .NET export preflight (Godot/templates/preset)'
    $godotRaw = & $env:GODOT_EXE --version 2>&1 | Out-String
    $godotExit = $LASTEXITCODE
    $godotVersion = $godotRaw.Trim()
    Write-Host "  GODOT_EXE=$env:GODOT_EXE"
    Write-Host "  Godot version=$godotVersion (exit=$godotExit)"
    if ($godotExit -ne 0) {
        throw "Could not query the Godot version (exit $godotExit)."
    }
    if ($godotVersion -notmatch '^4\.8\.stable\.mono\.official\.') {
        throw "Expected Godot 4.8.stable .NET (mono) official build, got '$godotVersion'."
    }

    if (-not (Test-Path -LiteralPath $presetFile)) {
        throw "Missing export preset file: $presetFile"
    }
    $presetText = Get-Content -LiteralPath $presetFile -Raw
    if ($presetText -notmatch '(?m)^name="Windows Desktop"\r?$' -or
        $presetText -notmatch '(?m)^platform="Windows Desktop"\r?$' -or
        $presetText -notmatch '(?m)^binary_format/architecture="x86_64"\r?$' -or
        $presetText -notmatch '(?m)^dotnet/include_scripts_content=false\r?$') {
        throw 'export_presets.cfg is missing the Windows Desktop / x86_64 / no-C#-source preset settings.'
    }

    $templateDir = Join-Path $env:APPDATA 'Godot\export_templates\4.8.stable.mono'
    $requiredTemplateFiles = @(
        'version.txt',
        'windows_release_x86_64.exe',
        'windows_release_x86_64_console.exe',
        'windows_debug_x86_64.exe',
        'windows_debug_x86_64_console.exe'
    )
    foreach ($name in $requiredTemplateFiles) {
        $path = Join-Path $templateDir $name
        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
            throw "Missing Godot 4.8 .NET export template '$name' in '$templateDir'. Install the official Godot_v4.8-stable_mono_export_templates.tpz there."
        }
    }
    $templateVersion = (Get-Content -LiteralPath (Join-Path $templateDir 'version.txt') -Raw).Trim()
    if ($templateVersion -ne '4.8.stable.mono') {
        throw "Export template version mismatch: expected '4.8.stable.mono', got '$templateVersion'."
    }
    $releaseTemplate = Get-Item -LiteralPath (Join-Path $templateDir 'windows_release_x86_64.exe')
    Write-Host "  Templates=$templateDir (version=$templateVersion, release_x86_64=$($releaseTemplate.Length) bytes)"

    Write-Host '[2/6] Assert BastionDuel.sln Release maps to Release (not Debug)'
    $slnLog = & dotnet build 'BastionDuel.sln' -c Release --nologo -v minimal 2>&1 | Out-String
    $slnExit = $LASTEXITCODE
    Write-Host $slnLog.Trim()
    if ($slnExit -ne 0) {
        throw "dotnet build BastionDuel.sln -c Release failed with exit code $slnExit."
    }
    $gameLine = ($slnLog -split "`r?`n" | Where-Object { $_ -match 'BastionDuel\s+->\s+' } | Select-Object -First 1)
    if (-not $gameLine) {
        throw 'Could not find the BastionDuel build output line in the solution Release build log.'
    }
    if ($gameLine -notmatch '[\\/]Release[\\/]BastionDuel\.dll') {
        throw "BastionDuel.sln Release still builds the game as non-Release: $($gameLine.Trim())"
    }
    Write-Host "  sln Release -> $($gameLine.Trim())"

    Write-Host '[3/6] dotnet build BastionDuel.csproj -c Release (direct project, no sln mapping)'
    $directLog = & dotnet build 'BastionDuel.csproj' -c Release --nologo -v minimal 2>&1 | Out-String
    $directExit = $LASTEXITCODE
    Write-Host $directLog.Trim()
    if ($directExit -ne 0) {
        throw "dotnet build BastionDuel.csproj -c Release failed with exit code $directExit."
    }
    $gameDll = Join-Path $projectRoot '.godot\mono\temp\bin\Release\BastionDuel.dll'
    if (-not (Test-Path -LiteralPath $gameDll -PathType Leaf)) {
        throw "Release game assembly was not produced at '$gameDll'."
    }
    Write-Host "  Release assembly=$gameDll"

    Write-Host '[4/6] Clean ignored output directory and run Godot non-headless export'
    $buildsRoot = [System.IO.Path]::GetFullPath((Join-Path $projectRoot 'export\builds'))
    $outputDir = [System.IO.Path]::GetFullPath((Join-Path $projectRoot $outputDirRelative))
    if (-not $outputDir.StartsWith($buildsRoot + [System.IO.Path]::DirectorySeparatorChar, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing to clean export output outside '$buildsRoot': $outputDir"
    }
    # Godot scans the project tree on every editor/export start. Local
    # verification output (screenshots/logs) and the export directory itself
    # must never enter the resource filesystem or the PCK. `.gdignore` is
    # Godot's native per-directory exclusion and works even when the ignored
    # directory is recreated locally; the preset exclude_filter is a second
    # line of defense.
    foreach ($ignoredDir in @((Join-Path $projectRoot 'artifacts'), $buildsRoot)) {
        if (-not (Test-Path -LiteralPath $ignoredDir)) {
            New-Item -ItemType Directory -Path $ignoredDir -Force | Out-Null
        }
        $gdignore = Join-Path $ignoredDir '.gdignore'
        if (-not (Test-Path -LiteralPath $gdignore)) {
            [System.IO.File]::WriteAllText($gdignore, '')
        }
    }
    if (Test-Path -LiteralPath $outputDir) {
        Remove-Item -LiteralPath $outputDir -Recurse -Force
    }
    New-Item -ItemType Directory -Path $outputDir -Force | Out-Null

    # Deliberately NOT --headless: this machine's Godot 4.8.0 .NET editor
    # crashes in headless editor/import paths. The CLI export waits for the
    # normal export process and returns its exit code.
    $exportLog = & $env:GODOT_EXE --path $projectRoot --export-release $presetName $outputRelative 2>&1 | Out-String
    $exportExit = $LASTEXITCODE
    Write-Host $exportLog.Trim()
    if ($exportExit -ne 0) {
        throw "Godot export failed with exit code $exportExit."
    }

    Write-Host '[5/6] Copy the BastionCore runtime data files next to the exported executable'
    $runtimeDataFiles = @(
        'buildings.json',
        'abilities.json',
        'units.json',
        'damage_matrix.json',
        'human_production.json',
        'nightelf_production.json',
        'mech_production.json',
        'orc_production.json',
        'north_production.json',
        'elf_production.json',
        'naga_production.json',
        'chaos_production.json',
        'undead_production.json',
        'fallen_production.json',
        'm1\human_mirror.json'
    )
    foreach ($relative in $runtimeDataFiles) {
        $source = Join-Path $projectRoot (Join-Path 'data' $relative)
        $destination = Join-Path $outputDir (Join-Path 'data' $relative)
        $destinationParent = Split-Path -Parent $destination
        if (-not (Test-Path -LiteralPath $destinationParent)) {
            New-Item -ItemType Directory -Path $destinationParent -Force | Out-Null
        }
        Copy-Item -LiteralPath $source -Destination $destination -Force
    }

    Write-Host '[6/6] Verify exported package contents'
    $exePath = Join-Path $outputDir 'BastionDuel.exe'
    $pckPath = Join-Path $outputDir 'BastionDuel.pck'
    foreach ($required in @($exePath, $pckPath, (Join-Path $outputDir 'BastionDuel.console.exe'))) {
        if (-not (Test-Path -LiteralPath $required -PathType Leaf)) {
            throw "Expected export output is missing: $required"
        }
        if ((Get-Item -LiteralPath $required).Length -le 0) {
            throw "Expected export output is empty: $required"
        }
    }
    $dataDirs = @(Get-ChildItem -LiteralPath $outputDir -Directory | Where-Object { $_.Name -match '^data_BastionDuel_windows_x86_64$' })
    if ($dataDirs.Count -ne 1) {
        throw "Expected exactly one self-contained .NET runtime folder 'data_BastionDuel_windows_x86_64' in $outputDir."
    }
    $runtimeDir = $dataDirs[0].FullName
    foreach ($name in @('BastionDuel.dll', 'coreclr.dll', 'hostfxr.dll', 'hostpolicy.dll')) {
        if (-not (Test-Path -LiteralPath (Join-Path $runtimeDir $name) -PathType Leaf)) {
            throw "Self-contained .NET runtime file '$name' missing in '$runtimeDir'."
        }
    }
    foreach ($relative in $runtimeDataFiles) {
        $copy = Join-Path $outputDir (Join-Path 'data' $relative)
        if (-not (Test-Path -LiteralPath $copy -PathType Leaf)) {
            throw "Runtime data file missing from export: $copy"
        }
    }

    $forbiddenExtensions = @('.cs', '.csproj', '.sln', '.py', '.ps1', '.md', '.pdb')
    $forbiddenNames = @('artifacts', 'tests', 'docs', 'tools', '.superpowers', '.git', 'src', 'export_presets.cfg')
    $exportedFiles = @(Get-ChildItem -LiteralPath $outputDir -Recurse -File)
    $forbidden = @($exportedFiles | Where-Object {
        ($forbiddenExtensions -contains $_.Extension.ToLowerInvariant()) -or
        ($forbiddenNames -contains $_.Name) -or
        ($_.FullName.Substring($outputDir.Length) -match '(?i)\\(artifacts|tests|docs|tools|\.superpowers|\.git|src)\\')
    })
    if ($forbidden.Count -gt 0) {
        throw "Export unexpectedly contains source/artifacts-like files: $($forbidden.FullName -join ', ')"
    }

    $totalBytes = ($exportedFiles | Measure-Object -Property Length -Sum).Sum
    Write-Host ("  files={0} total_bytes={1:N0} runtime_dir={2}" -f $exportedFiles.Count, $totalBytes, (Split-Path -Leaf $runtimeDir))
    foreach ($item in @($exePath, (Join-Path $outputDir 'BastionDuel.console.exe'), $pckPath, (Join-Path $runtimeDir 'BastionDuel.dll'))) {
        $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $item).Hash.ToLowerInvariant()
        $info = Get-Item -LiteralPath $item
        Write-Host ("  {0}  {1,12:N0}  {2}" -f $hash, $info.Length, $item.Substring($outputDir.Length + 1))
    }
    Write-Host "EXPORT OK -> $outputDir"
}
finally {
    Pop-Location
}
