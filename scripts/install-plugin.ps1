param(
    [switch] $Apply,
    [switch] $RestartPowerToysRun
)

$ErrorActionPreference = 'Stop'

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot '..')
$projectPath = Join-Path $repoRoot 'src\Community.PowerToys.Run.Plugin.Eject\Community.PowerToys.Run.Plugin.Eject.csproj'
$outputPath = Join-Path $repoRoot 'src\Community.PowerToys.Run.Plugin.Eject\bin\Release\net9.0-windows'
$installPath = Join-Path $env:LOCALAPPDATA 'Microsoft\PowerToys\PowerToys Run\Plugins\EjectDrive'

Write-Host "Build source : $projectPath"
Write-Host "Output       : $outputPath"
Write-Host "Install path : $installPath"

if (-not $Apply) {
    Write-Host ''
    Write-Host 'Preview only. Re-run with -Apply to build and copy the plugin.'
    Write-Host 'Add -RestartPowerToysRun to stop and relaunch PowerToys Run after copying.'
    exit 0
}

dotnet build $projectPath -c Release

if ($RestartPowerToysRun) {
    Get-Process PowerToys.PowerLauncher -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Seconds 2
}

New-Item -ItemType Directory -Force -Path $installPath | Out-Null
Copy-Item -Path (Join-Path $outputPath '*') -Destination $installPath -Recurse -Force

if ($RestartPowerToysRun) {
    $launcherPath = Join-Path $env:LOCALAPPDATA 'PowerToys\PowerToys.PowerLauncher.exe'
    if (Test-Path -LiteralPath $launcherPath) {
        Start-Process -FilePath $launcherPath -WindowStyle Hidden
    }
}

Write-Host "Installed EjectDrive plugin."

