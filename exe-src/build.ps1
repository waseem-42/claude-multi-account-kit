# Builds "New Claude Account.exe" in the kit folder. Run:  powershell -ExecutionPolicy Bypass -File .\exe-src\build.ps1
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$Src = $PSScriptRoot
$Kit = Split-Path $Src -Parent
$Ico = Join-Path $Src 'app.ico'

# Icon: orange rounded square with a white "+"
function New-Png([int]$s) {
    $bmp = New-Object Drawing.Bitmap $s, $s
    $g = [Drawing.Graphics]::FromImage($bmp); $g.SmoothingMode = 'AntiAlias'
    $r = [int]($s * 0.22); $d = [Math]::Max(2, $r * 2); $w = $s - 1
    $path = New-Object Drawing.Drawing2D.GraphicsPath
    $path.AddArc(0, 0, $d, $d, 180, 90); $path.AddArc($w - $d, 0, $d, $d, 270, 90)
    $path.AddArc($w - $d, $w - $d, $d, $d, 0, 90); $path.AddArc(0, $w - $d, $d, $d, 90, 90); $path.CloseFigure()
    $brush = New-Object Drawing.Drawing2D.LinearGradientBrush (New-Object Drawing.Rectangle 0, 0, $s, $s), ([Drawing.ColorTranslator]::FromHtml('#F08A5D')), ([Drawing.ColorTranslator]::FromHtml('#C8553D')), 90
    $g.FillPath($brush, $path)
    $t = [float]($s * 0.14); $l = [float]($s * 0.56); $c = [float]($s / 2)
    $g.FillRectangle([Drawing.Brushes]::White, $c - $l / 2, $c - $t / 2, $l, $t)
    $g.FillRectangle([Drawing.Brushes]::White, $c - $t / 2, $c - $l / 2, $t, $l)
    $g.Dispose(); $ms = New-Object IO.MemoryStream; $bmp.Save($ms, [Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose(); , $ms.ToArray()
}
$sizes = 16, 32, 48, 256
$pngs = foreach ($s in $sizes) { , (New-Png $s) }
$fs = [IO.File]::Create($Ico); $bw = New-Object IO.BinaryWriter $fs
$bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$sizes.Count)
$off = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $px = if ($sizes[$i] -ge 256) { 0 } else { $sizes[$i] }
    $bw.Write([byte]$px); $bw.Write([byte]$px); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([uint16]1); $bw.Write([uint16]32); $bw.Write([uint32]$pngs[$i].Length); $bw.Write([uint32]$off)
    $off += $pngs[$i].Length
}
foreach ($p in $pngs) { $bw.Write($p) }; $bw.Close()

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$out = Join-Path $Kit 'New Claude Account.exe'
$sources = @(Get-ChildItem -LiteralPath $Src -Filter *.cs | ForEach-Object FullName)
& $csc /nologo /target:winexe /optimize "/out:$out" "/win32icon:$Ico" `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll `
    /r:Microsoft.CSharp.dll /r:Microsoft.VisualBasic.dll /r:System.Web.Extensions.dll `
    "/resource:$(Join-Path $Kit 'Add-ClaudeAccount.ps1'),AddAccount.ps1" `
    "/resource:$(Join-Path $Kit 'claude-launcher.ps1'),Launcher.ps1" `
    $sources
if ($LASTEXITCODE -ne 0) { throw "Build failed" }
Write-Host "Built: $out" -ForegroundColor Green
