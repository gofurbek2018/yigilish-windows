$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

function New-Point([float]$X, [float]$Y) {
    [System.Drawing.PointF]::new($X, $Y)
}

function Add-RoundedRectangle($Path, [float]$X, [float]$Y, [float]$Width, [float]$Height, [float]$Radius) {
    $diameter = $Radius * 2
    $Path.AddArc($X, $Y, $diameter, $diameter, 180, 90)
    $Path.AddArc(($X + $Width - $diameter), $Y, $diameter, $diameter, 270, 90)
    $Path.AddArc(($X + $Width - $diameter), ($Y + $Height - $diameter), $diameter, $diameter, 0, 90)
    $Path.AddArc($X, ($Y + $Height - $diameter), $diameter, $diameter, 90, 90)
    $Path.CloseFigure()
}

function New-LogoFrame([int]$Size) {
    $bitmap = [System.Drawing.Bitmap]::new($Size, $Size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $tile = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $camera = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $ink = [System.Drawing.SolidBrush]::new([System.Drawing.ColorTranslator]::FromHtml('#17251D'))
    $light = [System.Drawing.SolidBrush]::new([System.Drawing.ColorTranslator]::FromHtml('#DDFCBA'))
    $background = [System.Drawing.Drawing2D.LinearGradientBrush]::new(
        (New-Point 5 4), (New-Point 57 61),
        [System.Drawing.ColorTranslator]::FromHtml('#DDFCBA'),
        [System.Drawing.ColorTranslator]::FromHtml('#9EDF80')
    )
    $stream = [IO.MemoryStream]::new()
    try {
        $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $graphics.ScaleTransform($Size / 64, $Size / 64)
        Add-RoundedRectangle $tile 2 2 60 60 16
        $graphics.FillPath($background, $tile)

        Add-RoundedRectangle $camera 12 20 32 22 6
        $graphics.FillPath($ink, $camera)
        $graphics.FillPolygon($ink, [System.Drawing.PointF[]]@(
            (New-Point 18 39), (New-Point 30 39), (New-Point 18 49)
        ))
        $graphics.FillPolygon($ink, [System.Drawing.PointF[]]@(
            (New-Point 41 27), (New-Point 52 21), (New-Point 52 41), (New-Point 41 35)
        ))
        $graphics.FillEllipse($light, 20, 28, 6, 6)
        $graphics.FillEllipse($light, 30, 28, 6, 6)
        $bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
        return ,$stream.ToArray()
    } finally {
        foreach ($resource in @($stream, $background, $light, $ink, $camera, $tile, $graphics, $bitmap)) {
            $resource.Dispose()
        }
    }
}

$sizes = @(16, 24, 32, 48, 64, 128, 256)
$frames = foreach ($size in $sizes) {
    @{ Size = $size; Bytes = (New-LogoFrame $size) }
}
[IO.File]::WriteAllBytes((Join-Path $PSScriptRoot 'Yigilish-logo.png'), $frames[-1].Bytes)

$stream = [IO.File]::Create((Join-Path $PSScriptRoot 'Yigilish.ico'))
$writer = [IO.BinaryWriter]::new($stream)
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$frames.Count)
    $offset = 6 + 16 * $frames.Count
    foreach ($frame in $frames) {
        $dimension = [byte]($frame.Size % 256)
        $writer.Write($dimension)
        $writer.Write($dimension)
        $writer.Write([byte]0)
        $writer.Write([byte]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([uint32]$frame.Bytes.Length)
        $writer.Write([uint32]$offset)
        $offset += $frame.Bytes.Length
    }
    foreach ($frame in $frames) {
        $writer.Write([byte[]]$frame.Bytes)
    }
} finally {
    $writer.Dispose()
}
