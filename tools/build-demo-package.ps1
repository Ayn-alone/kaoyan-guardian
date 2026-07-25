param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64"
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
$dotnet = Join-Path $repoRoot ".dotnet\dotnet.exe"
if (-not (Test-Path $dotnet)) {
    $dotnet = "dotnet"
}

$publishDir = Join-Path $repoRoot "publish"
$packageRoot = Join-Path $repoRoot "dist\KaoyanGuardian-Demo"
$zipPath = Join-Path $repoRoot "dist\KaoyanGuardian-Demo-win-x64.zip"

if (Test-Path $packageRoot) {
    Remove-Item -LiteralPath $packageRoot -Recurse -Force
}
New-Item -ItemType Directory -Force -Path $packageRoot | Out-Null

Get-Process KaoyanGuardian.App -ErrorAction SilentlyContinue | Stop-Process -Force

& $dotnet publish (Join-Path $repoRoot "src\KaoyanGuardian.App\KaoyanGuardian.App.csproj") `
    -c $Configuration `
    -r $Runtime `
    --self-contained true `
    -o $publishDir `
    --no-restore

Copy-Item -Path (Join-Path $publishDir "*") -Destination $packageRoot -Recurse -Force
Copy-Item -Path (Join-Path $repoRoot "browser-extension") -Destination (Join-Path $packageRoot "browser-extension") -Recurse -Force
Copy-Item -Path (Join-Path $repoRoot "Install-KaoyanGuardian.cmd") -Destination $packageRoot -Force
Copy-Item -Path (Join-Path $repoRoot "README.md") -Destination $packageRoot -Force

if (Test-Path $zipPath) {
    Remove-Item -LiteralPath $zipPath -Force
}
Compress-Archive -Path (Join-Path $packageRoot "*") -DestinationPath $zipPath -Force

Write-Host "Demo package created:"
Write-Host $packageRoot
Write-Host $zipPath
