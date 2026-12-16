# Writes the icon and logo pack into assets\. The geometry here is the only source: edit it and run again.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$out = Join-Path $PSScriptRoot '..\assets'
New-Item -ItemType Directory -Force "$out\svg", "$out\png", "$out\logo" | Out-Null
$inv = [Globalization.CultureInfo]::InvariantCulture

$cyan = '#2EC9E6'; $tile = '#201F1F'; $white = '#FFFFFF'; $deep = '#0B4F66'

# A shape is a list of path commands (M, L, C, Z) with either a fill or a stroke.
function Shape($d, $fill, $stroke, $width) { @{ d = $d; fill = $fill; stroke = $stroke; width = $width } }
function RoundRect([double]$x, [double]$y, [double]$w, [double]$h, [double]$r) {
    $k = $r * 0.4477 # distance of a Bezier control point from the corner
    $a = $x + $w; $b = $y + $h
    "M $($x+$r) $y L $($a-$r) $y C $($a-$k) $y $a $($y+$k) $a $($y+$r) L $a $($b-$r) " +
    "C $a $($b-$k) $($a-$k) $b $($a-$r) $b L $($x+$r) $b C $($x+$k) $b $x $($b-$k) $x $($b-$r) " +
    "L $x $($y+$r) C $x $($y+$k) $($x+$k) $y $($x+$r) $y Z"
}

# Detailed mark, 1024 grid: used from 48 px up.
$detailed = @(
    Shape (RoundRect 32 32 960 960 220) $tile
    Shape (RoundRect 192 204 640 468 20) $null $cyan 48
    Shape 'M 190 562 L 288 562 L 368 410 L 434 592 L 502 320 L 578 580 L 612 512 L 640 552 L 678 468 L 736 562 L 834 562' $null $cyan 46
    Shape 'M 452 694 L 572 694 L 592 772 L 432 772 Z' $cyan
    Shape (RoundRect 352 764 320 48 24) $cyan
)

# Simplified mark, 16 grid: used up to 40 px.
function Small($line) {
    Shape 'M 1 1 L 15 1 L 15 11 L 1 11 Z' $null $cyan 2
    Shape 'M 2 8 L 5 8 L 7 3.5 L 9.5 9 L 11 6 L 14 6' $null $line 1.5
    Shape 'M 6 12 L 10 12 L 10 14 L 6 14 Z' $cyan
    Shape 'M 4 14 L 12 14 L 12 16 L 4 16 Z' $cyan
}
$trayDark = @(Small $white) # for a dark taskbar
$trayLight = @(Small $deep) # for a light taskbar

function ConvertTo-Path([string]$d) {
    $t = $d.Trim() -split '\s+'
    $path = [Drawing.Drawing2D.GraphicsPath]::new()
    $i = 0; $x = 0.0; $y = 0.0
    while ($i -lt $t.Count) {
        $c = $t[$i++]
        $n = @{ M = 2; L = 2; C = 6; Z = 0 }[$c]
        $v = @(for ($k = 0; $k -lt $n; $k++) { [float]::Parse($t[$i++], $inv) })
        switch ($c) {
            'M' { $path.StartFigure(); $x = $v[0]; $y = $v[1] }
            'L' { $path.AddLine([float]$x, [float]$y, $v[0], $v[1]); $x = $v[0]; $y = $v[1] }
            'C' { $path.AddBezier([float]$x, [float]$y, $v[0], $v[1], $v[2], $v[3], $v[4], $v[5]); $x = $v[4]; $y = $v[5] }
            'Z' { $path.CloseFigure() }
        }
    }
    $path
}

function Add-Shapes($g, $shapes) {
    foreach ($s in $shapes) {
        $path = ConvertTo-Path $s.d
        if ($s.fill) {
            $brush = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml($s.fill))
            $g.FillPath($brush, $path); $brush.Dispose()
        } else {
            $pen = [Drawing.Pen]::new([Drawing.ColorTranslator]::FromHtml($s.stroke), [float]$s.width)
            $pen.LineJoin = 'Round'
            $g.DrawPath($pen, $path); $pen.Dispose()
        }
        $path.Dispose()
    }
}

function New-Canvas([int]$w, [int]$h) {
    $bitmap = [Drawing.Bitmap]::new($w, $h)
    $g = [Drawing.Graphics]::FromImage($bitmap)
    $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality'; $g.InterpolationMode = 'HighQualityBicubic'
    $bitmap, $g
}

# The app icon at one size. Small sizes put the simplified mark on the tile.
function New-AppIcon([int]$size) {
    $bitmap, $g = New-Canvas $size $size
    if ($size -ge 48) {
        $g.ScaleTransform($size / 1024, $size / 1024)
        Add-Shapes $g $detailed
    } else {
        $g.ScaleTransform($size / 1024, $size / 1024)
        Add-Shapes $g @($detailed[0])
        $g.ResetTransform()
        $pad = [Math]::Max(1, [Math]::Round($size / 16))
        $g.TranslateTransform($pad, $pad)
        $g.ScaleTransform(($size - 2 * $pad) / 16, ($size - 2 * $pad) / 16)
        Add-Shapes $g $trayDark
    }
    $g.Dispose(); $bitmap
}

function New-TrayIcon([int]$size, $shapes) {
    $bitmap, $g = New-Canvas $size $size
    $g.ScaleTransform($size / 16, $size / 16)
    Add-Shapes $g $shapes
    $g.Dispose(); $bitmap
}

# An .ico holding one PNG per size.
function Save-Ico([string]$file, $bitmaps) {
    $images = @(foreach ($b in $bitmaps) {
        $m = [IO.MemoryStream]::new(); $b.Save($m, [Drawing.Imaging.ImageFormat]::Png)
        @{ size = $b.Width; bytes = $m.ToArray() }
    })
    $w = [IO.BinaryWriter]::new([IO.File]::Create($file))
    $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$images.Count)
    $offset = 6 + 16 * $images.Count
    foreach ($i in $images) {
        $side = [byte]($i.size % 256) # 0 means 256
        $w.Write($side); $w.Write($side); $w.Write([byte]0); $w.Write([byte]0)
        $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$i.bytes.Length); $w.Write([uint32]$offset)
        $offset += $i.bytes.Length
    }
    foreach ($i in $images) { $w.Write([byte[]]$i.bytes) }
    $w.Dispose()
}

function ConvertTo-Svg($shapes) {
    foreach ($s in $shapes) {
        if ($s.fill) { "  <path d=`"$($s.d)`" fill=`"$($s.fill)`"/>" }
        else { "  <path d=`"$($s.d)`" fill=`"none`" stroke=`"$($s.stroke)`" stroke-width=`"$($s.width)`" stroke-linejoin=`"round`"/>" }
    }
}
function Save-Svg([string]$file, [string]$viewBox, $body) {
    Set-Content $file (@("<svg xmlns=`"http://www.w3.org/2000/svg`" viewBox=`"$viewBox`">") + $body + '</svg>')
}

Save-Svg "$out\svg\app.svg" '0 0 1024 1024' (ConvertTo-Svg $detailed)
Save-Svg "$out\svg\tray-dark-taskbar.svg" '0 0 16 16' (ConvertTo-Svg $trayDark)
Save-Svg "$out\svg\tray-light-taskbar.svg" '0 0 16 16' (ConvertTo-Svg $trayLight)

foreach ($size in 16, 20, 24, 32, 40, 48, 64, 128, 256, 512, 1024) {
    $b = New-AppIcon $size; $b.Save("$out\png\app-$size.png"); $b.Dispose()
}
Save-Ico "$out\app.ico" @(16, 20, 24, 32, 40, 48, 64, 128, 256 | ForEach-Object { New-AppIcon $_ })
Save-Ico "$out\tray.ico" @(16, 20, 24, 32, 40, 48, 64 | ForEach-Object { New-TrayIcon $_ $trayDark })
Save-Ico "$out\tray-light.ico" @(16, 20, 24, 32, 40, 48, 64 | ForEach-Object { New-TrayIcon $_ $trayLight })

# Horizontal logo: the mark and the name, with the text turned into outlines so the SVG needs no font.
function Get-Word([string]$text, [string]$face, [double]$x) {
    $path = [Drawing.Drawing2D.GraphicsPath]::new()
    $family = [Drawing.FontFamily]::new($face)
    $path.AddString($text, $family, 0, 112, [Drawing.PointF]::new($x, 52), [Drawing.StringFormat]::GenericTypographic)
    $p = $path.PathPoints; $types = $path.PathTypes
    $d = [Text.StringBuilder]::new()
    function N($pt) { [string]::Format($inv, '{0:0.##} {1:0.##}', $pt.X, $pt.Y) }
    for ($i = 0; $i -lt $p.Count; $i++) {
        switch ($types[$i] -band 7) {
            0 { [void]$d.Append("M $(N $p[$i]) ") }
            1 { [void]$d.Append("L $(N $p[$i]) ") }
            3 { [void]$d.Append("C $(N $p[$i]) $(N $p[$i+1]) $(N $p[$i+2]) "); $i += 2 }
        }
        if ($types[$i] -band 128) { [void]$d.Append('Z ') }
    }
    @{ d = $d.ToString().Trim(); right = $path.GetBounds().Right }
}

foreach ($theme in @{ name = 'logo-on-dark'; ink = $white; accent = $cyan }, @{ name = 'logo-on-light'; ink = $tile; accent = '#0E7C99' }) {
    $name = Get-Word 'Taskbar Monitor' 'Segoe UI Semibold' 300
    $lite = Get-Word 'Lite' 'Segoe UI' ($name.right + 34)
    $width = [int][Math]::Ceiling($lite.right + 24)
    $words = @((Shape $name.d $theme.ink), (Shape $lite.d $theme.accent))

    Save-Svg "$out\logo\$($theme.name).svg" "0 0 $width 256" (@('  <g transform="scale(0.25)">') + (ConvertTo-Svg $detailed) + '  </g>' + (ConvertTo-Svg $words))

    $bitmap, $g = New-Canvas ($width * 2) 512
    $g.ScaleTransform(0.5, 0.5); Add-Shapes $g $detailed
    $g.ResetTransform(); $g.ScaleTransform(2, 2); Add-Shapes $g $words
    $g.Dispose(); $bitmap.Save("$out\logo\$($theme.name).png"); $bitmap.Dispose()
}

# Setup wizard pictures (Inno Setup reads BMP): a tall panel with the logo stacked, and a small corner icon.
New-Item -ItemType Directory -Force "$out\installer" | Out-Null
$bitmap, $g = New-Canvas 410 797
$g.Clear([Drawing.ColorTranslator]::FromHtml($tile))
$g.TranslateTransform(85, 190); $g.ScaleTransform(240 / 1024, 240 / 1024); Add-Shapes $g $detailed
$g.ResetTransform()
$font = 'Segoe UI Semibold', 'Segoe UI Semibold', 'Segoe UI'
$y = 455
foreach ($i in 0..2) {
    $text = ('Taskbar', 'Monitor', 'Lite')[$i]
    $path = [Drawing.Drawing2D.GraphicsPath]::new()
    $path.AddString($text, [Drawing.FontFamily]::new($font[$i]), 0, 62, [Drawing.PointF]::new(0, 0), [Drawing.StringFormat]::GenericTypographic)
    $move = [Drawing.Drawing2D.Matrix]::new(); $move.Translate((410 - $path.GetBounds().Width) / 2 - $path.GetBounds().X, $y + $i * 76)
    $path.Transform($move)
    $brush = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml($(if ($i -eq 2) { $cyan } else { $white })))
    $g.FillPath($brush, $path); $brush.Dispose(); $path.Dispose()
}
$g.Dispose(); $bitmap.Save("$out\installer\wizard.bmp", [Drawing.Imaging.ImageFormat]::Bmp); $bitmap.Dispose()
$bitmap, $g = New-Canvas 165 165
$g.Clear([Drawing.Color]::White); $g.ScaleTransform(165 / 1024, 165 / 1024); Add-Shapes $g $detailed
$g.Dispose(); $bitmap.Save("$out\installer\wizard-small.bmp", [Drawing.Imaging.ImageFormat]::Bmp); $bitmap.Dispose()

"Wrote $((Get-ChildItem $out -Recurse -File).Count) files to $((Resolve-Path $out).Path)"
