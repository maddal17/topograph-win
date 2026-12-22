$ErrorActionPreference = "Stop"

$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$RepoRoot = Split-Path -Parent $ScriptDir
$Solution = Join-Path $RepoRoot "Topograph.sln"
$DistDir = Join-Path $RepoRoot "dist\Topograph-win-x64"
$ZipPath = Join-Path $RepoRoot "dist\Topograph-win-x64.zip"

Write-Host "[1/4] Running Core xUnit tests..."
dotnet test $Solution -c Release

Write-Host "[2/4] Publishing Topograph.App & Topograph CLI (win-x64 self-contained)..."
if (Test-Path $DistDir) { Remove-Item -Recurse -Force $DistDir }
New-Item -ItemType Directory -Force -Path (Join-Path $DistDir "Resources") | Out-Null

dotnet publish (Join-Path $RepoRoot "src\Topograph.App\Topograph.App.csproj") `
    -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=false `
    -o $DistDir

dotnet publish (Join-Path $RepoRoot "src\Topograph.Cli\Topograph.Cli.csproj") `
    -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=false `
    -o $DistDir

Write-Host "[3/4] Bundling plantuml.jar..."
$JarTarget = Join-Path $DistDir "Resources\plantuml.jar"
if ($env:PLANTUML_JAR -and (Test-Path $env:PLANTUML_JAR)) {
    Copy-Item $env:PLANTUML_JAR $JarTarget -Force
} elseif (-not (Test-Path $JarTarget)) {
    $DownloadUrl = "https://github.com/plantuml/plantuml/releases/latest/download/plantuml.jar"
    Write-Host "  Downloading plantuml.jar from $DownloadUrl"
    Invoke-WebRequest -Uri $DownloadUrl -OutFile $JarTarget
}

Write-Host "[4/4] Creating portable ZIP package..."
if (Test-Path $ZipPath) { Remove-Item -Force $ZipPath }
Compress-Archive -Path "$DistDir\*" -DestinationPath $ZipPath
Write-Host "Build complete: $ZipPath"
