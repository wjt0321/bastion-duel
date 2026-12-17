# 在当前 PowerShell 会话启用本项目的本地工具链（请用点源加载）：
#   . .\tools\env.ps1
#
# 仅修改当前进程的环境变量；不改系统设置。
# 可用已有的 GODOT_EXE / DOTNET_ROOT / NUGET_PACKAGES 覆盖。

$projectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path

if (-not $env:GODOT_EXE -or -not (Test-Path -LiteralPath $env:GODOT_EXE)) {
    $cursor = $projectRoot
    for ($level = 0; $level -lt 6 -and $cursor; $level++) {
        $candidateDir = Join-Path $cursor 'Godot_v4.8-stable_mono_win64'
        $candidateExe = Join-Path $candidateDir 'Godot_v4.8-stable_mono_win64_console.exe'
        if (Test-Path -LiteralPath $candidateExe) {
            $env:GODOT_EXE = (Resolve-Path -LiteralPath $candidateExe).Path
            break
        }
        $parent = Split-Path -Parent $cursor
        if (-not $parent -or $parent -eq $cursor) {
            break
        }
        $cursor = $parent
    }
}

$dotnetDir = 'E:\DevCache\dotnet'
if (Test-Path -LiteralPath (Join-Path $dotnetDir 'dotnet.exe')) {
    $env:DOTNET_ROOT = $dotnetDir
    $pathParts = $env:PATH -split ';'
    if ($pathParts -notcontains $dotnetDir) {
        $env:PATH = "$dotnetDir;$env:PATH"
    }
}

if (-not $env:NUGET_PACKAGES) {
    $env:NUGET_PACKAGES = 'E:\DevCache\nuget-packages'
}

$env:DOTNET_NOLOGO = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
