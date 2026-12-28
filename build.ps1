param(
    [string]$Version = "1.0.0"
)

$ErrorActionPreference = 'Stop'

$cleanVer = $Version.Trim().TrimStart('v', 'V')
if ($cleanVer -notmatch '^\d+\.\d+\.\d+(\.\d+)?$') {
    $cleanVer = "1.0.0"
}
$verParts = $cleanVer.Split('.')
while ($verParts.Length -lt 4) { $verParts += '0' }
$asmVer = ($verParts[0..3] -join '.')

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$srcDir = Join-Path $root 'src'
$distDir = Join-Path $root 'dist'
$outExe = Join-Path $distDir 'HadoPrint.exe'
$iconPath = Join-Path $distDir 'hadoprint.ico'

New-Item -ItemType Directory -Force -Path $distDir | Out-Null

# Stamp version into AssemblyInfo.cs and Models.cs
$asmInfoPath = Join-Path $srcDir 'AssemblyInfo.cs'
if (Test-Path $asmInfoPath) {
    $asmText = [System.IO.File]::ReadAllText($asmInfoPath, [System.Text.Encoding]::UTF8)
    $asmText = [regex]::Replace($asmText, 'AssemblyVersion\("[^"]+"\)', "AssemblyVersion(`"$asmVer`")")
    $asmText = [regex]::Replace($asmText, 'AssemblyFileVersion\("[^"]+"\)', "AssemblyFileVersion(`"$asmVer`")")
    [System.IO.File]::WriteAllText($asmInfoPath, $asmText, [System.Text.Encoding]::UTF8)
}

$modelsPath = Join-Path $srcDir 'Models.cs'
if (Test-Path $modelsPath) {
    $mText = [System.IO.File]::ReadAllText($modelsPath, [System.Text.Encoding]::UTF8)
    $mText = [regex]::Replace($mText, 'public const string AppVersion = "[^"]+";', "public const string AppVersion = `"$cleanVer`";")
    [System.IO.File]::WriteAllText($modelsPath, $mText, [System.Text.Encoding]::UTF8)
}

# Generate a clean crisp printer .ico for Hado Print
Add-Type -AssemblyName System.Drawing
$bmp = New-Object System.Drawing.Bitmap(64, 64)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.Clear([System.Drawing.Color]::Transparent)

$bgBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(37, 99, 235))
$g.FillEllipse($bgBrush, 2, 2, 60, 60)

$whiteBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::White)
$g.FillRectangle($whiteBrush, 20, 12, 24, 14)

$bodyBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(241, 245, 249))
$g.FillRectangle($bodyBrush, 12, 24, 40, 20)

$darkBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(30, 41, 59))
$g.FillRectangle($darkBrush, 18, 36, 28, 6)

$g.FillRectangle($whiteBrush, 20, 38, 24, 15)
$linePen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(100, 116, 139), 2)
$g.DrawLine($linePen, 24, 43, 40, 43)
$g.DrawLine($linePen, 24, 48, 36, 48)

$ledBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(16, 185, 129))
$g.FillEllipse($ledBrush, 43, 28, 5, 5)

$g.Dispose()

$msPng = New-Object System.IO.MemoryStream
$bmp.Save($msPng, [System.Drawing.Imaging.ImageFormat]::Png)
$pngBytes = $msPng.ToArray()
$msPng.Dispose()
$bmp.Dispose()

$fs = [System.IO.File]::Create($iconPath)
$bw = New-Object System.IO.BinaryWriter($fs)
$bw.Write([uint16]0)
$bw.Write([uint16]1)
$bw.Write([uint16]1)
$bw.Write([byte]64)
$bw.Write([byte]64)
$bw.Write([byte]0)
$bw.Write([byte]0)
$bw.Write([uint16]1)
$bw.Write([uint16]32)
$bw.Write([uint32]$pngBytes.Length)
$bw.Write([uint32]22)
$bw.Write($pngBytes)
$bw.Flush()
$bw.Close()
$fs.Close()

# Compile C# sources with .NET Framework 4.x csc.exe
$fw = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fw 'csc.exe'
$winmd = 'C:\Windows\System32\WinMetadata'

$csFiles = Get-ChildItem -Path $srcDir -Filter '*.cs' | ForEach-Object { $_.FullName }

$args = @(
    '/nologo',
    '/target:winexe',
    '/optimize+',
    '/platform:anycpu',
    "/out:$outExe",
    "/win32icon:$iconPath",
    '/r:System.dll',
    '/r:System.Core.dll',
    '/r:System.Drawing.dll',
    '/r:System.Windows.Forms.dll',
    '/r:System.Web.Extensions.dll',
    "/r:$fw\System.Runtime.dll",
    "/r:$fw\System.Runtime.WindowsRuntime.dll",
    "/r:$fw\System.Threading.Tasks.dll",
    "/r:$fw\System.IO.dll",
    "/r:$winmd\Windows.Foundation.winmd",
    "/r:$winmd\Windows.Storage.winmd",
    "/r:$winmd\Windows.Data.winmd",
    "/r:$winmd\Windows.UI.winmd"
) + $csFiles

Write-Host "Dang bien dich HadoPrint.exe v$cleanVer..." -ForegroundColor Cyan
& $csc @args

if ($LASTEXITCODE -ne 0) {
    Write-Host "Bien dich THAT BAI!" -ForegroundColor Red
    exit $LASTEXITCODE
}

Remove-Item -Path $iconPath -Force -ErrorAction SilentlyContinue
$info = Get-Item $outExe
Write-Host ("Bien dich THANH CONG: {0} v{1} ({2:N0} KB)" -f $info.FullName, $cleanVer, ($info.Length / 1024)) -ForegroundColor Green
