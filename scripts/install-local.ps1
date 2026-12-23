param(
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA "Programs\Topograph")
)

$ErrorActionPreference = "Stop"

$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$RepoRoot = Split-Path -Parent $ScriptDir

$DotnetExe = if ($env:DOTNET_EXE -and (Test-Path $env:DOTNET_EXE)) {
    $env:DOTNET_EXE
} elseif (Test-Path (Join-Path $HOME ".dotnet\dotnet.exe")) {
    Join-Path $HOME ".dotnet\dotnet.exe"
} else {
    "dotnet"
}

$StageRoot = Join-Path $env:TEMP ("topograph-win-stage-" + [Guid]::NewGuid().ToString("N"))
$StageApp = Join-Path $StageRoot "app"
$StageCli = Join-Path $StageRoot "cli"
$CliInstallDir = Join-Path $InstallDir "cli"

try {
    Write-Host "Using dotnet: $DotnetExe"
    Write-Host "Target install dir: $InstallDir"

    Write-Host "[1/4] Publishing Topograph.App (win-x64 self-contained)..."
    & $DotnetExe publish (Join-Path $RepoRoot "src\Topograph.App\Topograph.App.csproj") `
        -c Release -r win-x64 --self-contained true `
        -p:PublishSingleFile=false `
        -o $StageApp
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    Write-Host "[2/4] Publishing Topograph.Cli (win-x64 self-contained)..."
    & $DotnetExe publish (Join-Path $RepoRoot "src\Topograph.Cli\Topograph.Cli.csproj") `
        -c Release -r win-x64 --self-contained true `
        -p:PublishSingleFile=false `
        -o $StageCli
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    Write-Host "[3/4] Updating local installation (preserving runtime/ and Resources/plantuml.jar)..."
    $running = Get-Process -Name "Topograph" -ErrorAction SilentlyContinue | Where-Object {
        $_.Path -and ($_.Path -like "$InstallDir*")
    }
    if ($running) {
        Write-Host "  Stopping running Topograph instance(s)..."
        $running | Stop-Process -Force
        Start-Sleep -Milliseconds 500
    }

    New-Item -ItemType Directory -Force -Path $InstallDir | Out-Null
    New-Item -ItemType Directory -Force -Path $CliInstallDir | Out-Null

    # Copy app payload without touching runtime/, cli/, or Resources/plantuml.jar
    robocopy $StageApp $InstallDir /E /XD (Join-Path $InstallDir "runtime") (Join-Path $InstallDir "cli") /XF "plantuml.jar" /NFL /NDL /NJH /NJS /NC /NS /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "robocopy app failed with exit code $LASTEXITCODE" }

    # Copy CLI payload without touching cli/runtime/ junctions
    robocopy $StageCli $CliInstallDir /E /XD (Join-Path $CliInstallDir "runtime") /NFL /NDL /NJH /NJS /NC /NS /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "robocopy cli failed with exit code $LASTEXITCODE" }

    Write-Host "[4/4] Verifying installed resources and runtime..."
    $requiredResources = @("bpmn", "compare", "drawio", "impact", "json", "manual", "markdown", "mermaid", "plantuml", "sqlddl", "swagger")
    $missing = @()
    foreach ($res in $requiredResources) {
        $resPath = Join-Path $InstallDir "Resources\$res"
        if (-not (Test-Path $resPath)) { $missing += "Resources\$res" }
    }
    foreach ($check in @(
        "Topograph.exe",
        "cli\topograph.exe",
        "Resources\plantuml.jar",
        "runtime\jre\bin\java.exe",
        "runtime\graphviz\bin\dot.exe"
    )) {
        if (-not (Test-Path (Join-Path $InstallDir $check))) { $missing += $check }
    }

    if ($missing.Count -gt 0) {
        throw "Install verification failed. Missing: $($missing -join ', ')"
    }

    Write-Host "Local Topograph update complete: $InstallDir"
    exit 0
}
finally {
    if (Test-Path $StageRoot) {
        Remove-Item -Recurse -Force $StageRoot -ErrorAction SilentlyContinue
    }
}
