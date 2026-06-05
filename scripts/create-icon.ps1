$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$assets = Join-Path $repoRoot "assets"
$iconPath = Join-Path $assets "CDriveMonitor.ico"

New-Item -ItemType Directory -Force -Path $assets | Out-Null

Add-Type -AssemblyName System.Drawing

function New-RoundedRectPath {
  param(
    [System.Drawing.RectangleF]$Rect,
    [float]$Radius
  )

  $path = New-Object System.Drawing.Drawing2D.GraphicsPath
  $diameter = $Radius * 2
  $path.AddArc($Rect.X, $Rect.Y, $diameter, $diameter, 180, 90)
  $path.AddArc($Rect.Right - $diameter, $Rect.Y, $diameter, $diameter, 270, 90)
  $path.AddArc($Rect.Right - $diameter, $Rect.Bottom - $diameter, $diameter, $diameter, 0, 90)
  $path.AddArc($Rect.X, $Rect.Bottom - $diameter, $diameter, $diameter, 90, 90)
  $path.CloseFigure()
  return $path
}

function New-IconDibBytes {
  param([int]$Size)

  $bmp = New-Object System.Drawing.Bitmap $Size, $Size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
  $g = [System.Drawing.Graphics]::FromImage($bmp)
  $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
  $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
  $g.Clear([System.Drawing.Color]::Transparent)

  $scale = $Size / 256.0
  $outer = New-Object System.Drawing.RectangleF (12 * $scale), (12 * $scale), (232 * $scale), (232 * $scale)
  $outerPath = New-RoundedRectPath $outer (42 * $scale)
  $bg = New-Object System.Drawing.Drawing2D.LinearGradientBrush $outer, ([System.Drawing.Color]::FromArgb(20, 31, 42)), ([System.Drawing.Color]::FromArgb(42, 55, 68)), 45
  $g.FillPath($bg, $outerPath)

  $glow = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(34, 98, 202, 181))
  $g.FillEllipse($glow, (28 * $scale), (26 * $scale), (190 * $scale), (190 * $scale))

  $ringRect = New-Object System.Drawing.RectangleF (48 * $scale), (44 * $scale), (160 * $scale), (160 * $scale)
  $trackPen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(72, 255, 255, 255)), (20 * $scale)
  $trackPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
  $trackPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
  $g.DrawArc($trackPen, $ringRect, 135, 270)

  $accentPen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255, 70, 211, 181)), (20 * $scale)
  $accentPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
  $accentPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
  $g.DrawArc($accentPen, $ringRect, 135, 210)

  $accentPen2 = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255, 70, 150, 238)), (20 * $scale)
  $accentPen2.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
  $accentPen2.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
  $g.DrawArc($accentPen2, $ringRect, 328, 17)

  $centerBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(238, 27, 38, 50))
  $g.FillEllipse($centerBrush, (72 * $scale), (68 * $scale), (112 * $scale), (112 * $scale))

  $fontSize = [Math]::Max(10, 56 * $scale)
  $font = New-Object System.Drawing.Font "Segoe UI", $fontSize, ([System.Drawing.FontStyle]::Bold), ([System.Drawing.GraphicsUnit]::Pixel)
  $textBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(250, 255, 255, 255))
  $format = New-Object System.Drawing.StringFormat
  $format.Alignment = [System.Drawing.StringAlignment]::Center
  $format.LineAlignment = [System.Drawing.StringAlignment]::Center
  $textRect = New-Object System.Drawing.RectangleF (56 * $scale), (65 * $scale), (144 * $scale), (92 * $scale)
  $g.DrawString("C:", $font, $textBrush, $textRect, $format)

  $driveRect = New-Object System.Drawing.RectangleF (58 * $scale), (164 * $scale), (140 * $scale), (34 * $scale)
  $drivePath = New-RoundedRectPath $driveRect (10 * $scale)
  $driveBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(230, 238, 244, 250))
  $g.FillPath($driveBrush, $drivePath)

  $slotPen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(120, 31, 42, 55)), (4 * $scale)
  $slotPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
  $slotPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
  $g.DrawLine($slotPen, (78 * $scale), (181 * $scale), (146 * $scale), (181 * $scale))
  $ledBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 52, 210, 129))
  $g.FillEllipse($ledBrush, (164 * $scale), (174 * $scale), (14 * $scale), (14 * $scale))

  $ms = New-Object System.IO.MemoryStream
  $writer = New-Object System.IO.BinaryWriter $ms
  $writer.Write([UInt32]40)
  $writer.Write([Int32]$Size)
  $writer.Write([Int32]($Size * 2))
  $writer.Write([UInt16]1)
  $writer.Write([UInt16]32)
  $writer.Write([UInt32]0)
  $writer.Write([UInt32]($Size * $Size * 4))
  $writer.Write([Int32]0)
  $writer.Write([Int32]0)
  $writer.Write([UInt32]0)
  $writer.Write([UInt32]0)

  for ($y = $Size - 1; $y -ge 0; $y--) {
    for ($x = 0; $x -lt $Size; $x++) {
      $pixel = $bmp.GetPixel($x, $y)
      $writer.Write([byte]$pixel.B)
      $writer.Write([byte]$pixel.G)
      $writer.Write([byte]$pixel.R)
      $writer.Write([byte]$pixel.A)
    }
  }

  $maskRowBytes = [int]([Math]::Ceiling($Size / 32.0) * 4)
  $writer.Write((New-Object byte[] ($maskRowBytes * $Size)))
  $writer.Flush()
  $bytes = $ms.ToArray()

  foreach ($item in @($ledBrush, $slotPen, $driveBrush, $drivePath, $format, $textBrush, $font, $centerBrush, $accentPen2, $accentPen, $trackPen, $glow, $bg, $outerPath, $g, $bmp, $writer, $ms)) {
    if ($item -ne $null) { $item.Dispose() }
  }

  return ,$bytes
}

$sizes = @(256, 128, 64, 48, 32, 16)
$images = @()
foreach ($size in $sizes) {
  $images += [pscustomobject]@{
    Size = $size
    Bytes = New-IconDibBytes $size
  }
}

$fs = [System.IO.File]::Create($iconPath)
$writer = New-Object System.IO.BinaryWriter $fs
$writer.Write([UInt16]0)
$writer.Write([UInt16]1)
$writer.Write([UInt16]$images.Count)

$offset = 6 + (16 * $images.Count)
foreach ($image in $images) {
  $dimension = if ($image.Size -ge 256) { 0 } else { $image.Size }
  $writer.Write([byte]$dimension)
  $writer.Write([byte]$dimension)
  $writer.Write([byte]0)
  $writer.Write([byte]0)
  $writer.Write([UInt16]1)
  $writer.Write([UInt16]32)
  $writer.Write([UInt32]$image.Bytes.Length)
  $writer.Write([UInt32]$offset)
  $offset += $image.Bytes.Length
}

foreach ($image in $images) {
  $writer.Write($image.Bytes)
}

$writer.Dispose()
$fs.Dispose()

Write-Host "Created: $iconPath"
