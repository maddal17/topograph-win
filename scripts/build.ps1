$ErrorActionPreference = "Stop"

$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$RepoRoot = Split-Path -Parent $ScriptDir
$Solution = Join-Path $RepoRoot "Topograph.sln"
$DistDir = Join-Path $RepoRoot "dist\Topograph-win-x64"
$CliDistDir = Join-Path $DistDir "cli"
$ZipPath = Join-Path $RepoRoot "dist\Topograph-win-x64.zip"

$DotnetExe = if ($env:DOTNET_EXE -and (Test-Path $env:DOTNET_EXE)) {
    $env:DOTNET_EXE
} elseif (Test-Path (Join-Path $HOME ".dotnet\dotnet.exe")) {
    Join-Path $HOME ".dotnet\dotnet.exe"
} else {
    "dotnet"
}

Write-Host "Using dotnet: $DotnetExe"

Write-Host "[1/4] Preparing plantuml.jar..."
if (Test-Path $DistDir) { Remove-Item -Recurse -Force $DistDir }
New-Item -ItemType Directory -Force -Path (Join-Path $DistDir "Resources") | Out-Null
New-Item -ItemType Directory -Force -Path $CliDistDir | Out-Null

$JarTarget = Join-Path $DistDir "Resources\plantuml.jar"
if ($env:PLANTUML_JAR -and (Test-Path $env:PLANTUML_JAR)) {
    Copy-Item $env:PLANTUML_JAR $JarTarget -Force
} else {
    $LocalInstalledJar = Join-Path $env:LOCALAPPDATA "Programs\Topograph\Resources\plantuml.jar"
    if (Test-Path $LocalInstalledJar) {
        Write-Host "  Copying local plantuml.jar from $LocalInstalledJar"
        Copy-Item $LocalInstalledJar $JarTarget -Force
    } else {
        $DownloadUrl = "https://github.com/plantuml/plantuml/releases/latest/download/plantuml.jar"
        Write-Host "  Downloading plantuml.jar from $DownloadUrl"
        Invoke-WebRequest -Uri $DownloadUrl -OutFile $JarTarget -UseBasicParsing
    }
}
$env:PLANTUML_JAR = $JarTarget

Write-Host "[2/4] Running Core xUnit tests..."
& $DotnetExe test $Solution -c Release
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "[3/4] Publishing Topograph.App & Topograph CLI (win-x64 self-contained)..."
& $DotnetExe publish (Join-Path $RepoRoot "src\Topograph.App\Topograph.App.csproj") `
    -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=false `
    -o $DistDir
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

& $DotnetExe publish (Join-Path $RepoRoot "src\Topograph.Cli\Topograph.Cli.csproj") `
    -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=false `
    -o $CliDistDir
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "[4/4] Creating portable ZIP package..."
if (Test-Path $ZipPath) { Remove-Item -Force $ZipPath }
Compress-Archive -Path "$DistDir\*" -DestinationPath $ZipPath
Write-Host "Build complete: $ZipPath"
