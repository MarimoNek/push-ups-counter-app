# Builds build\PushUps.exe. Needs only the .NET SDK for its compiler; the app itself
# runs on the .NET Framework that ships with Windows.
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$out = Join-Path $root 'build'
New-Item -ItemType Directory -Force $out | Out-Null

# Icon: an arrow pushing up off the floor line.
Add-Type -AssemblyName System.Drawing
$pngs = foreach ($s in 256, 64, 48, 32, 24, 16) {
    $bmp = New-Object System.Drawing.Bitmap $s, $s
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.PixelOffsetMode = 'HighQuality'
    $r = $s * 0.44
    $tile = New-Object System.Drawing.Drawing2D.GraphicsPath
    $e = $s - $r
    $tile.AddArc(0, 0, $r, $r, 180, 90); $tile.AddArc($e, 0, $r, $r, 270, 90)
    $tile.AddArc($e, $e, $r, $r, 0, 90); $tile.AddArc(0, $e, $r, $r, 90, 90); $tile.CloseFigure()
    $g.FillPath((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(0xFF, 0x80, 0x64))), $tile)
    $pen = { param($c, $w) $p = New-Object System.Drawing.Pen $c, ($s * $w); $p.StartCap = 'Round'; $p.EndCap = 'Round'; $p.LineJoin = 'Round'; $p }
    $dark = & $pen ([System.Drawing.Color]::FromArgb(0x23, 0x24, 0x27)) 0.115
    $pt = { param($x, $y) New-Object System.Drawing.PointF ($s * $x), ($s * $y) }
    $g.DrawLines($dark, [System.Drawing.PointF[]]@((& $pt 0.29 0.42), (& $pt 0.5 0.22), (& $pt 0.71 0.42)))
    $g.DrawLine($dark, (& $pt 0.5 0.24), (& $pt 0.5 0.58))
    $g.DrawLine($dark, (& $pt 0.25 0.76), (& $pt 0.75 0.76))
    $g.Dispose()
    $m = New-Object System.IO.MemoryStream
    $bmp.Save($m, [System.Drawing.Imaging.ImageFormat]::Png)
    [pscustomobject]@{ Size = $s; Bytes = $m.ToArray() }
}
$ico = New-Object System.IO.MemoryStream
$w = New-Object System.IO.BinaryWriter $ico
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$pngs.Count)
$offset = 6 + 16 * $pngs.Count
foreach ($p in $pngs) {
    $w.Write([byte]($p.Size % 256)); $w.Write([byte]($p.Size % 256)); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$p.Bytes.Length); $w.Write([uint32]$offset)
    $offset += $p.Bytes.Length
}
foreach ($p in $pngs) { $w.Write([byte[]]$p.Bytes) }
[System.IO.File]::WriteAllBytes("$out\app.ico", $ico.ToArray())

$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$refs = 'mscorlib', 'System', 'System.Core', 'System.Xaml', 'WPF\WindowsBase', 'WPF\PresentationCore', 'WPF\PresentationFramework' |
    ForEach-Object { "/r:$fw\$_.dll" }
$csc = Get-ChildItem "$env:ProgramFiles\dotnet\sdk\*\Roslyn\bincore\csc.dll" | Select-Object -Last 1
if (-not $csc) { throw 'The .NET SDK was not found.' }

& dotnet exec $csc.FullName /nologo /noconfig /nostdlib+ /target:winexe /platform:x64 /optimize+ /debug- /langversion:latest /warnaserror+ `
    $refs "/win32icon:$out\app.ico" "/win32manifest:$root\src\app.manifest" "/out:$out\PushUps.exe" (Get-ChildItem "$root\src\*.cs").FullName
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
"Built $out\PushUps.exe ({0:N0} KB)" -f ((Get-Item "$out\PushUps.exe").Length / 1KB)
