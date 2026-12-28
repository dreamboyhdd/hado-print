param(
    [switch]$NoRun,
    [string]$Version = "1.0.3"
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$distDir = Join-Path $root 'dist'
$outExe = Join-Path $distDir 'HadoPrint.exe'

# 1. Close any running HadoPrint instances so dist\HadoPrint.exe is never locked
$running = Get-Process | Where-Object { $_.ProcessName -like 'HadoPrint*' }
if ($running) {
    Write-Host ("Dang dong {0} tien trinh HadoPrint cu..." -f $running.Count) -ForegroundColor Yellow
    $running | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 400
}

# 2. Clean old HadoPrint_local_test*.exe files
if (Test-Path $distDir) {
    Get-ChildItem -Path $distDir -Filter 'HadoPrint_local_test*.exe' -ErrorAction SilentlyContinue | ForEach-Object {
        try { Remove-Item $_.FullName -Force -ErrorAction Stop } catch {}
    }
}

# 3. Compile fresh dist\HadoPrint.exe (~1 second)
& (Join-Path $root 'build.ps1') -Version $Version
if ($LASTEXITCODE -ne 0) {
    Write-Host "Build that bai (exit $LASTEXITCODE)." -ForegroundColor Red
    exit $LASTEXITCODE
}

# 4. Launch app automatically unless -NoRun is passed
if (-not $NoRun -and (Test-Path $outExe)) {
    Write-Host "Dang mo $outExe ..." -ForegroundColor Green
    Start-Process -FilePath $outExe -WorkingDirectory $distDir
}
