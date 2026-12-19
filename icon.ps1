$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$sizes = 16, 24, 32, 48, 64, 128, 256
$tile = [Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(20, 68, 63))
$paper = [Drawing.Pen]::new([Drawing.Color]::FromArgb(246, 248, 234), 4)
$mint = [Drawing.Pen]::new([Drawing.Color]::FromArgb(155, 231, 190), 4)
foreach ($pen in $paper, $mint) {
    $pen.StartCap = $pen.EndCap = [Drawing.Drawing2D.LineCap]::Round
    $pen.LineJoin = [Drawing.Drawing2D.LineJoin]::Round
}
$outline = [Drawing.Drawing2D.GraphicsPath]::new()
$outline.AddArc(2, 2, 28, 28, 180, 90)
$outline.AddArc(34, 2, 28, 28, 270, 90)
$outline.AddArc(34, 34, 28, 28, 0, 90)
$outline.AddArc(2, 34, 28, 28, 90, 90)
$outline.CloseFigure()

$frames = @(
    foreach ($size in $sizes) {
        $bitmap = [Drawing.Bitmap]::new($size, $size, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $graphics = [Drawing.Graphics]::FromImage($bitmap)
        $png = [IO.MemoryStream]::new()
        try {
            $graphics.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
            $graphics.ScaleTransform($size / 64.0, $size / 64.0)
            $graphics.FillPath($tile, $outline)
            $graphics.DrawLines($paper, [Drawing.Point[]]@(
                [Drawing.Point]::new(13, 22), [Drawing.Point]::new(17, 26), [Drawing.Point]::new(24, 18)
            ))
            $graphics.DrawLine($paper, 31, 22, 47, 22)
            $graphics.DrawLines($paper, [Drawing.Point[]]@(
                [Drawing.Point]::new(13, 38), [Drawing.Point]::new(17, 42), [Drawing.Point]::new(24, 34)
            ))
            $graphics.DrawEllipse($mint, 32, 30, 21, 21)
            $graphics.DrawLines($mint, [Drawing.PointF[]]@(
                [Drawing.PointF]::new(42.5, 35), [Drawing.PointF]::new(42.5, 40.5), [Drawing.PointF]::new(46.5, 40.5)
            ))
            $bitmap.Save($png, [Drawing.Imaging.ImageFormat]::Png)
            [pscustomobject]@{ Size = $size; Data = $png.ToArray() }
        } finally {
            $png.Dispose()
            $graphics.Dispose()
            $bitmap.Dispose()
        }
    }
)
$outline.Dispose()
$mint.Dispose()
$paper.Dispose()
$tile.Dispose()

$ico = [IO.BinaryWriter]::new([IO.File]::Create((Join-Path $PSScriptRoot 'youdu.ico')))
try {
    $ico.Write([uint16]0)
    $ico.Write([uint16]1)
    $ico.Write([uint16]$frames.Count)
    $offset = 6 + 16 * $frames.Count
    foreach ($frame in $frames) {
        # ICO encodes a dimension of 256 as zero.
        $dimension = [byte]($frame.Size % 256)
        $ico.Write([byte[]]@($dimension, $dimension, 0, 0))
        $ico.Write([uint16]1)
        $ico.Write([uint16]32)
        $ico.Write([int]$frame.Data.Length)
        $ico.Write([int]$offset)
        $offset += $frame.Data.Length
    }
    foreach ($frame in $frames) {
        $ico.Write($frame.Data)
    }
} finally {
    $ico.Dispose()
}
