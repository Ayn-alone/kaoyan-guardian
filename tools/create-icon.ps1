Add-Type -AssemblyName System.Drawing

$root = Split-Path -Parent $PSScriptRoot
$assetDir = Join-Path $root 'src\KaoyanGuardian.App\Assets'
New-Item -ItemType Directory -Force -Path $assetDir | Out-Null
$icoPath = Join-Path $assetDir 'AppIcon.ico'

$bitmap = New-Object System.Drawing.Bitmap 256, 256
$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
$graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$graphics.Clear([System.Drawing.Color]::FromArgb(236, 231, 223))

$bg = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(143, 167, 160))
$warm = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(199, 165, 116))
$danger = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(185, 143, 138))
$line = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(251, 250, 247)), 10
$dark = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(53, 58, 54)), 8

$graphics.FillEllipse($bg, 28, 28, 200, 200)
$graphics.FillEllipse($danger, 70, 70, 116, 116)
$graphics.FillEllipse($warm, 112, 34, 32, 32)
$graphics.DrawEllipse($line, 58, 58, 140, 140)
$graphics.DrawLine($dark, 128, 128, 128, 82)
$graphics.DrawLine($dark, 128, 128, 160, 146)

$pngStream = New-Object System.IO.MemoryStream
$bitmap.Save($pngStream, [System.Drawing.Imaging.ImageFormat]::Png)
$png = $pngStream.ToArray()
$out = New-Object System.IO.MemoryStream
$writer = New-Object System.IO.BinaryWriter $out
$writer.Write([UInt16]0)
$writer.Write([UInt16]1)
$writer.Write([UInt16]1)
$writer.Write([byte]0)
$writer.Write([byte]0)
$writer.Write([byte]0)
$writer.Write([byte]0)
$writer.Write([UInt16]1)
$writer.Write([UInt16]32)
$writer.Write([UInt32]$png.Length)
$writer.Write([UInt32]22)
$writer.Write($png)
$writer.Flush()
[System.IO.File]::WriteAllBytes($icoPath, $out.ToArray())

$graphics.Dispose()
$bitmap.Dispose()
$writer.Dispose()
$out.Dispose()
$pngStream.Dispose()
Write-Output $icoPath
