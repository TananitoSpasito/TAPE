Add-Type -AssemblyName System.Drawing
$image = [Drawing.Bitmap]::new(128,128)
$g = [Drawing.Graphics]::FromImage($image)
$g.Clear([Drawing.Color]::FromArgb(255,12,12,14))
$brush = [Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(255,255,113,60))
$i = 0
foreach ($h in 32,68,98,58,28) {
    $g.FillRectangle($brush,16+$i*20,(128-$h)/2,15,$h)
    $i++
}
$icon = [Drawing.Icon]::FromHandle($image.GetHicon())
$f = [IO.File]::Create((Join-Path $PSScriptRoot 'Tape.ico'))
$icon.Save($f)
$f.Close()
$icon.Dispose()
$image.Dispose()
$g.Dispose()
$brush.Dispose()
