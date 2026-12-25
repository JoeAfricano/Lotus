# The Lotus mark for raster copies. The app icon, tray, installer and README logo now come from the master art
# docs/brand/lotus-icone.png (New-LotusIconBitmap); the vector drawing below is the previous mark, kept for reference.
# Older note: one master drawing for every raster copy (app icon, tray, installer, README), the same geometry,
# layers and colors as src/Lotus.App/Controls/LotusMark.cs (and docs/brand/lotus-mark.svg). Dot-source it, then call
# New-LotusMarkBitmap. Rendered 4x larger and reduced with a high-quality filter, so edges stay smooth at any size;
# at 24 px and below the detail is simplified (no sparks, shadows or inner light, a bolder rim) so the flower stays legible.
# Depth: one light from the top left; each petal folds along its middle, casts a shadow behind, the core has a glint.
Add-Type -AssemblyName System.Drawing

$script:LotusGeometry = @{
    BackLeft  = 'M31,50 C18,50 7,43 2,31 C14,30 25,37 31,50 Z'; BackRight = 'M33,50 C46,50 57,43 62,31 C50,30 39,37 33,50 Z'
    MidLeft   = 'M30,48 C19,42 13,30 16,17 C25,23 30,34 30,48 Z'; MidRight  = 'M34,48 C45,42 51,30 48,17 C39,23 34,34 34,48 Z'
    Glint = 'M30.9,21.8 C31.8,22.6 32,25 31.1,27 C30.2,25.5 30.2,23.2 30.9,21.8 Z'
    Ground = 'M14,52 C22,48.5 42,48.5 50,52 C42,55.5 22,55.5 14,52 Z'
    Front = 'M32,7 C41,17 44,32 32,48 C20,32 23,17 32,7 Z'
    Light = 'M32,11.5 C36.5,17.5 38,24 35.5,31 C34,26 33,20 32,11.5 Z'
    Core  = 'M32,19 C35.6,24.5 36.2,31 32,37.5 C27.8,31 28.4,24.5 32,19 Z'
    Spark = 'M32,0.5 L33.6,3.6 L32,6 L30.4,3.6 Z M32,51 L34,55 L32,62.5 L30,55 Z M9,14 L10.4,16.5 L9,19 L7.6,16.5 Z M55,14 L56.4,16.5 L55,19 L53.6,16.5 Z'
}

# The shadow turns around each petal's base (x, y, degrees), as LotusMark.ShadowPivot in the app.
$script:LotusShadowPivot = @{ BackLeft = @(31, 50, -2.5); BackRight = @(33, 50, 2.5); MidLeft = @(30, 48, 2.5); MidRight = @(34, 48, 2.5); Front = @(32, 48, 2.5) }

function ConvertTo-LotusPath([string]$data, [float]$s, [float]$ox, [float]$oy) {
    $g = New-Object System.Drawing.Drawing2D.GraphicsPath
    $tokens = [regex]::Matches($data, '[MCLZ]|-?\d+(\.\d+)?') | ForEach-Object { $_.Value }
    $i = 0; $cur = $null; $start = $null
    function P($x, $y) { New-Object System.Drawing.PointF(($ox + [float]$x * $s), ($oy + [float]$y * $s)) }
    while ($i -lt $tokens.Count) {
        switch ($tokens[$i]) {
            'M' { $g.StartFigure(); $cur = P $tokens[$i + 1] $tokens[$i + 2]; $start = $cur; $i += 3 }
            'L' { $n = P $tokens[$i + 1] $tokens[$i + 2]; $g.AddLine($cur, $n); $cur = $n; $i += 3 }
            'C' { $a = P $tokens[$i + 1] $tokens[$i + 2]; $b = P $tokens[$i + 3] $tokens[$i + 4]; $n = P $tokens[$i + 5] $tokens[$i + 6]; $g.AddBezier($cur, $a, $b, $n); $cur = $n; $i += 7 }
            'Z' { $g.CloseFigure(); $cur = $start; $i += 1 }
            default { $i += 1 }
        }
    }
    $g
}

function New-LotusGradient([float]$y0, [float]$y1, [object[]]$stops) {
    # stops: @(@(offset, 'AARRGGBB'), ...) top to bottom
    $br = New-Object System.Drawing.Drawing2D.LinearGradientBrush((New-Object System.Drawing.PointF 0, $y0), (New-Object System.Drawing.PointF 0, ($y1 + 0.01)), [System.Drawing.Color]::Black, [System.Drawing.Color]::Black)
    $blend = New-Object System.Drawing.Drawing2D.ColorBlend $stops.Count
    $blend.Positions = [float[]]($stops | ForEach-Object { $_[0] })
    $blend.Colors = [System.Drawing.Color[]]($stops | ForEach-Object { [System.Drawing.Color]::FromArgb([Convert]::ToInt32($_[1], 16)) })
    $br.InterpolationColors = $blend; $br.WrapMode = 'TileFlipXY'; $br
}

# A fold across a petal's bounds: lit half, a crease in the middle, shaded half (same stops as LotusMarkFold in App.xaml).
function New-LotusFold([System.Drawing.RectangleF]$b, [bool]$down) {
    $p0 = if ($down) { New-Object System.Drawing.PointF(($b.X + 0.3 * $b.Width), $b.Y) } else { New-Object System.Drawing.PointF($b.X, ($b.Y + 0.3 * $b.Height)) }
    $p1 = if ($down) { New-Object System.Drawing.PointF(($b.X + 0.7 * $b.Width), ($b.Bottom + 0.01)) } else { New-Object System.Drawing.PointF(($b.Right + 0.01), ($b.Y + 0.7 * $b.Height)) }
    $br = New-Object System.Drawing.Drawing2D.LinearGradientBrush($p0, $p1, [System.Drawing.Color]::Black, [System.Drawing.Color]::Black)
    $blend = New-Object System.Drawing.Drawing2D.ColorBlend 4
    $blend.Positions = [float[]]@(0, $(if ($down) { 0.45 } else { 0.47 }), 0.5, 1)
    $blend.Colors = [System.Drawing.Color[]]@(([System.Drawing.Color]::FromArgb($(if ($down) { 0x30 } else { 0x48 }), 255, 140, 196)), ([System.Drawing.Color]::FromArgb(6, 255, 255, 255)), ([System.Drawing.Color]::FromArgb(0x38, 32, 0, 16)), ([System.Drawing.Color]::FromArgb($(if ($down) { 0x60 } else { 0x5C }), 32, 0, 16)))
    $br.InterpolationColors = $blend; $br.WrapMode = 'TileFlipXY'; $br
}

function New-LotusRounded([float]$x, [float]$y, [float]$w, [float]$r) {
    $g = New-Object System.Drawing.Drawing2D.GraphicsPath; $d = 2 * $r
    $g.AddArc($x, $y, $d, $d, 180, 90); $g.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $g.AddArc($x + $w - $d, $y + $w - $d, $d, $d, 0, 90); $g.AddArc($x, $y + $w - $d, $d, $d, 90, 90); $g.CloseFigure(); $g
}

# The app icon (since 2.0.10): the master art docs\brand\lotus-icone.png reduced to one size and cut to the rounded tile
# (corner radius 20% of the side). Drawn 4x larger and reduced with a high-quality filter, like the vector mark below.
function New-LotusIconBitmap([int]$Size) {
    $k = 4; $big = $Size * $k
    $art = [System.Drawing.Image]::FromFile((Join-Path $PSScriptRoot "..\docs\brand\lotus-icone.png"))
    $scaled = New-Object System.Drawing.Bitmap $big, $big, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $gs = [System.Drawing.Graphics]::FromImage($scaled); $gs.InterpolationMode = 'HighQualityBicubic'; $gs.PixelOffsetMode = 'HighQuality'
    $gs.DrawImage($art, (New-Object System.Drawing.Rectangle 0, 0, $big, $big)); $gs.Dispose(); $art.Dispose()
    $bmp = New-Object System.Drawing.Bitmap $big, $big, ([System.Drawing.Imaging.PixelFormat]::Format32bppPArgb)
    $gr = [System.Drawing.Graphics]::FromImage($bmp); $gr.SmoothingMode = 'AntiAlias'; $gr.PixelOffsetMode = 'HighQuality'; $gr.Clear([System.Drawing.Color]::Transparent)
    $inset = [Math]::Round($Size * 2 / 256.0) * $k
    $gr.FillPath((New-Object System.Drawing.TextureBrush $scaled), (New-LotusRounded $inset $inset ($big - 2 * $inset) ([Math]::Round($Size * 0.2) * $k)))
    $gr.Dispose(); $scaled.Dispose()
    $out = New-Object System.Drawing.Bitmap $Size, $Size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g2 = [System.Drawing.Graphics]::FromImage($out); $g2.InterpolationMode = 'HighQualityBicubic'; $g2.PixelOffsetMode = 'HighQuality'; $g2.CompositingQuality = 'HighQuality'
    $g2.DrawImage($bmp, (New-Object System.Drawing.Rectangle 0, 0, $Size, $Size), 0, 0, $big, $big, 'Pixel'); $g2.Dispose(); $bmp.Dispose()
    $out
}

# Draws the mark into a size x size bitmap. -Tile gives the app icon (New-LotusIconBitmap, from the master art); without
# it, the older vector flower below. -Fill is the share of the side the 64-unit flower takes.
function New-LotusMarkBitmap([int]$Size, [switch]$Tile, [double]$Fill = 0.78) {
    if ($Tile) { return New-LotusIconBitmap $Size }
    $k = 4; $big = $Size * $k
    $bmp = New-Object System.Drawing.Bitmap $big, $big, ([System.Drawing.Imaging.PixelFormat]::Format32bppPArgb)
    $gr = [System.Drawing.Graphics]::FromImage($bmp)
    $gr.SmoothingMode = 'AntiAlias'; $gr.PixelOffsetMode = 'HighQuality'; $gr.CompositingQuality = 'HighQuality'; $gr.Clear([System.Drawing.Color]::Transparent)
    $simple = $Size -le 24
    if ($Tile) {
        $inset = [Math]::Max(0.5, $Size / 128.0) * $k
        $t = New-LotusRounded $inset $inset ($big - 2 * $inset) ($big * 0.225)
        $bg = New-Object System.Drawing.Drawing2D.LinearGradientBrush((New-Object System.Drawing.PointF 0, 0), (New-Object System.Drawing.PointF $big, $big), [System.Drawing.Color]::FromArgb(255, 50, 17, 37), [System.Drawing.Color]::FromArgb(255, 15, 7, 13))
        $gr.FillPath($bg, $t)
        # A faint rose glow behind the flower and a fine rose-gold edge.
        $glow = New-Object System.Drawing.Drawing2D.GraphicsPath; $glow.AddEllipse([float]($big * 0.12), [float]($big * 0.14), [float]($big * 0.76), [float]($big * 0.72))
        $pg = New-Object System.Drawing.Drawing2D.PathGradientBrush $glow; $pg.CenterColor = [System.Drawing.Color]::FromArgb($(if ($simple) { 40 } else { 70 }), 214, 48, 111); $pg.SurroundColors = @([System.Drawing.Color]::FromArgb(0, 214, 48, 111))
        $gr.SetClip($t); $gr.FillPath($pg, $glow); $gr.ResetClip()
        $edge = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(90, 238, 193, 168)), ([float]([Math]::Max(1, $Size / 96.0) * $k))
        $gr.DrawPath($edge, $t)
    }
    $fill = if ($Tile -and $simple) { [Math]::Min(0.9, $Fill + 0.1) } else { $Fill }
    $s = $big * $fill / 64; $o = ($big - 64 * $s) / 2; $oy = $o + ($(if ($Tile) { 0.5 } else { 0 })) * $s
    function L($name) { ConvertTo-LotusPath $script:LotusGeometry[$name] $s $o $oy }
    $y = { param($u) $oy + $u * $s }
    $rim = New-LotusGradient (& $y 0) (& $y 64) @(@(0, 'FFFFF8EF'), @(0.25, 'FFF4D2B8'), @(0.5, 'FFD49276'), @(0.72, 'FFF6D8C2'), @(1, 'FFA9684F'))
    $back = New-LotusGradient (& $y 30) (& $y 50) @(@(0, 'FFB8185A'), @(0.6, 'FF7E0E3E'), @(1, 'FF4A0824'))
    $mid = New-LotusGradient (& $y 17) (& $y 48) @(@(0, 'FFE0408C'), @(0.6, 'FFA8155A'), @(1, 'FF650B33'))
    $front = New-LotusGradient (& $y 7) (& $y 48) @(@(0, 'FFFF7DB7'), @(0.3, 'FFF0479A'), @(0.72, 'FFC2185B'), @(1, 'FF7A0E3B'))
    $light = New-LotusGradient (& $y 11.5) (& $y 31) @(@(0, 'CCFFE6F1'), @(1, '00FFE6F1'))
    $width = [float]($(if ($simple) { 3.0 } elseif ($Size -le 48) { 2.4 } else { 2.0 }) * $s)
    $pen = New-Object System.Drawing.Pen($rim, $width); $pen.LineJoin = 'Round'
    if (-not $simple) {
        $gp = L 'Ground'; $gb = $gp.GetBounds(); $gg = New-Object System.Drawing.Drawing2D.PathGradientBrush $gp
        $gg.CenterColor = [System.Drawing.Color]::FromArgb(0x99, 0, 0, 0); $gg.SurroundColors = @([System.Drawing.Color]::FromArgb(0, 0, 0, 0)); $gr.FillPath($gg, $gp)
    }
    $shadow = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(128, 42, 4, 18))
    foreach ($layer in @(@('BackLeft', $back, $true), @('BackRight', $back, $true), @('MidLeft', $mid, $false), @('MidRight', $mid, $false), @('Front', $front, $false))) {
        $p = L $layer[0]
        if (-not $simple) { $c = $p.Clone(); $pv = $script:LotusShadowPivot[$layer[0]]; $m = New-Object System.Drawing.Drawing2D.Matrix; $m.RotateAt([float]$pv[2], (New-Object System.Drawing.PointF(($o + $pv[0] * $s), ($oy + $pv[1] * $s)))); $c.Transform($m); $gr.FillPath($shadow, $c) }
        $gr.FillPath($layer[1], $p); $gr.FillPath((New-LotusFold $p.GetBounds() $layer[2]), $p); $gr.DrawPath($pen, $p)
    }
    if (-not $simple) { $gr.FillPath($light, (L 'Light')) }
    $core = L 'Core'; $cb = $core.GetBounds()
    $cg = New-Object System.Drawing.Drawing2D.PathGradientBrush $core; $cg.CenterPoint = New-Object System.Drawing.PointF(($cb.X + $cb.Width / 2), ($cb.Y + $cb.Height * 0.35))
    $cg.CenterColor = [System.Drawing.Color]::FromArgb(255, 255, 243, 230); $cg.SurroundColors = @([System.Drawing.Color]::FromArgb(255, 214, 150, 118))
    $gr.FillPath($cg, $core)
    if (-not $simple) { $gr.FillPath((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(180, 255, 255, 255))), (L 'Glint')) }
    if ($Size -ge 32) { $gr.FillPath($rim, (L 'Spark')) }
    $gr.Dispose()
    # Reduce 4x with a high-quality filter.
    $out = New-Object System.Drawing.Bitmap $Size, $Size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g2 = [System.Drawing.Graphics]::FromImage($out); $g2.InterpolationMode = 'HighQualityBicubic'; $g2.PixelOffsetMode = 'HighQuality'; $g2.CompositingQuality = 'HighQuality'
    $g2.DrawImage($bmp, (New-Object System.Drawing.Rectangle 0, 0, $Size, $Size), 0, 0, $big, $big, 'Pixel'); $g2.Dispose(); $bmp.Dispose()
    $out
}

function ConvertTo-LotusPng([System.Drawing.Bitmap]$bmp) { $ms = New-Object System.IO.MemoryStream; $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png); , $ms.ToArray() }
