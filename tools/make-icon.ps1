# Draws src\hallow.ico (the app icon): a periwinkle "Aa" on the Hallow dark tile (just "A" at the smallest sizes). Run once; the .ico is committed.
Add-Type -AssemblyName System.Drawing
$sizes = 16, 20, 24, 32, 40, 48, 64, 256
function RoundRect([single]$x, [single]$y, [single]$w, [single]$h, [single]$r) {
    $p = New-Object Drawing.Drawing2D.GraphicsPath
    $p.AddArc($x, $y, 2 * $r, 2 * $r, 180, 90); $p.AddArc($x + $w - 2 * $r, $y, 2 * $r, 2 * $r, 270, 90)
    $p.AddArc($x + $w - 2 * $r, $y + $h - 2 * $r, 2 * $r, 2 * $r, 0, 90); $p.AddArc($x, $y + $h - 2 * $r, 2 * $r, 2 * $r, 90, 90); $p.CloseFigure(); $p
}
$pngs = foreach ($s in $sizes) {
    $b = New-Object Drawing.Bitmap $s, $s
    $g = [Drawing.Graphics]::FromImage($b); $g.SmoothingMode = 'AntiAlias'; $g.TextRenderingHint = 'AntiAliasGridFit'; $g.Clear([Drawing.Color]::Transparent)
    $w = [single]($s - 1)
    $g.FillPath((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(0x21, 0x1B, 0x2A))), (RoundRect 0 0 $w $w ([single]($s * 0.22))))
    $peri = [Drawing.Color]::FromArgb(0xB8, 0xA6, 0xFF); $deep = [Drawing.Color]::FromArgb(0x8E, 0x7B, 0xE0)
    $text = if ($s -ge 24) { 'Aa' } else { 'A' }
    $fam = New-Object Drawing.FontFamily 'Georgia'
    $path = New-Object Drawing.Drawing2D.GraphicsPath
    $em = [single]($s * $(if ($s -ge 24) { 0.62 } else { 0.78 }))
    $path.AddString($text, $fam, [int][Drawing.FontStyle]::Bold, $em, (New-Object Drawing.PointF 0, 0), [Drawing.StringFormat]::GenericTypographic)
    $r = $path.GetBounds()
    $m = New-Object Drawing.Drawing2D.Matrix
    $m.Translate([single](($s - $r.Width) / 2 - $r.X), [single](($s - $r.Height) / 2 - $r.Y + $s * 0.02))
    $path.Transform($m)
    $g.FillPath((New-Object Drawing.SolidBrush $peri), $path)
    if ($s -ge 32) { $pen = New-Object Drawing.Pen $deep, ([single][Math]::Max(1, $s * 0.035)); $g.DrawLine($pen, [single]($s * 0.2), [single]($s * 0.82), [single]($s * 0.8), [single]($s * 0.82)) }
    $g.Dispose(); $ms = New-Object IO.MemoryStream; $b.Save($ms, [Drawing.Imaging.ImageFormat]::Png); $b.Dispose(); , $ms.ToArray()
}
$out = New-Object IO.MemoryStream; $bw = New-Object IO.BinaryWriter $out
$bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$sizes.Count)
$off = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $bw.Write([byte]($s % 256)); $bw.Write([byte]($s % 256)); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([uint16]1); $bw.Write([uint16]32); $bw.Write([uint32]$pngs[$i].Length); $bw.Write([uint32]$off); $off += $pngs[$i].Length
}
foreach ($p in $pngs) { $bw.Write($p) }
[IO.File]::WriteAllBytes((Join-Path $PSScriptRoot '..\src\hallow.ico'), $out.ToArray())
"Wrote src\hallow.ico"
