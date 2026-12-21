$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$destination = Join-Path (Split-Path -Parent $PSScriptRoot) 'src\OledAmbient.Screensaver\Assets'
New-Item -ItemType Directory -Path $destination -Force | Out-Null

function New-RoundedPath([single]$x, [single]$y, [single]$width, [single]$height, [single]$radius) {
    $path = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $diameter = 2 * $radius
    $path.AddArc($x, $y, $diameter, $diameter, 180, 90)
    $path.AddArc(($x + $width - $diameter), $y, $diameter, $diameter, 270, 90)
    $path.AddArc(($x + $width - $diameter), ($y + $height - $diameter), $diameter, $diameter, 0, 90)
    $path.AddArc($x, ($y + $height - $diameter), $diameter, $diameter, 90, 90)
    $path.CloseFigure()
    return ,$path
}

$canvas = [System.Drawing.Bitmap]::new(1024, 1024)
$graphics = [System.Drawing.Graphics]::FromImage($canvas)
$graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$graphics.ScaleTransform(4, 4)
$tile = New-RoundedPath 8 8 240 240 52
$background = [System.Drawing.Drawing2D.LinearGradientBrush]::new(
    [System.Drawing.Point]::new(0, 0), [System.Drawing.Point]::new(256, 256),
    [System.Drawing.ColorTranslator]::FromHtml('#142B39'), [System.Drawing.ColorTranslator]::FromHtml('#03070D'))
$graphics.FillPath($background, $tile)
$screen = New-RoundedPath 35 57 186 126 16
$black = [System.Drawing.SolidBrush]::new([System.Drawing.ColorTranslator]::FromHtml('#03090F'))
$graphics.FillPath($black, $screen)
$gradient = [System.Drawing.Drawing2D.LinearGradientBrush]::new(
    [System.Drawing.Point]::new(35, 57), [System.Drawing.Point]::new(221, 183),
    [System.Drawing.ColorTranslator]::FromHtml('#74FFE5'), [System.Drawing.ColorTranslator]::FromHtml('#6286FF'))
$frame = [System.Drawing.Pen]::new($gradient, 7)
$graphics.DrawPath($frame, $screen)

$wave = [System.Drawing.Drawing2D.GraphicsPath]::new()
$wave.AddBezier(49, 141, 87, 144, 84, 83, 124, 99)
$wave.AddBezier(124, 99, 160, 114, 165, 160, 207, 112)
foreach ($layer in @(@(23, 16), @(14, 30), @(7, 75))) {
    $glow = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb($layer[1], 65, 242, 211), $layer[0])
    $glow.StartCap = $glow.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $graphics.DrawPath($glow, $wave)
    $glow.Dispose()
}
$line = [System.Drawing.Pen]::new($gradient, 4)
$line.StartCap = $line.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
$graphics.DrawPath($line, $wave)
$graphics.FillEllipse($gradient, 178, 78, 7, 7)
$graphics.DrawLine($frame, 128, 186, 128, 202)
$stand = [System.Drawing.Pen]::new($gradient, 7)
$stand.StartCap = $stand.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
$graphics.DrawLine($stand, 100, 205, 156, 205)
$graphics.Dispose()

# PNG-compressed ICO frames keep transparency at every Windows shortcut size.
$frames = @()
foreach ($size in @(16, 24, 32, 48, 64, 128, 256)) {
    $bitmap = [System.Drawing.Bitmap]::new($size, $size)
    $resize = [System.Drawing.Graphics]::FromImage($bitmap)
    $resize.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $resize.DrawImage($canvas, 0, 0, $size, $size)
    $resize.Dispose()
    $stream = [System.IO.MemoryStream]::new()
    $bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
    if ($size -eq 256) { $bitmap.Save((Join-Path $destination 'OledAmbient.png'), [System.Drawing.Imaging.ImageFormat]::Png) }
    $frames += @{ Size = $size; Bytes = $stream.ToArray() }
    $stream.Dispose()
    $bitmap.Dispose()
}
$output = [System.IO.File]::Create((Join-Path $destination 'OledAmbient.ico'))
$writer = [System.IO.BinaryWriter]::new($output)
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$frames.Count)
    $offset = 6 + 16 * $frames.Count
    foreach ($entry in $frames) {
        $dimension = if ($entry.Size -eq 256) { 0 } else { $entry.Size }
        $writer.Write([byte]$dimension)
        $writer.Write([byte]$dimension)
        $writer.Write([uint16]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([uint32]$entry.Bytes.Length)
        $writer.Write([uint32]$offset)
        $offset += $entry.Bytes.Length
    }
    foreach ($entry in $frames) { $writer.Write([byte[]]$entry.Bytes) }
}
finally {
    $writer.Dispose()
    $canvas.Dispose()
    foreach ($resource in @($tile, $screen, $wave, $background, $black, $gradient, $frame, $line, $stand)) { $resource.Dispose() }
}
Write-Host "Ícone gerado em $destination"
