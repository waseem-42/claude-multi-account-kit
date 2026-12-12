# Add-ClaudeAccount.ps1
# Creates a desktop shortcut "Claude Code - <Name>" that runs Claude Code with its OWN login,
# separate from every other account, plus a coloured letter icon for it.
#
# Usage (from PowerShell, in this folder):
#   powershell -ExecutionPolicy Bypass -File .\Add-ClaudeAccount.ps1 -Name ali
#   powershell -ExecutionPolicy Bypass -File .\Add-ClaudeAccount.ps1 -Name ali -Letter A -Color "#2E9E5B" -Accent Green
#   powershell -ExecutionPolicy Bypass -File .\Add-ClaudeAccount.ps1 -Name ali -StartMenu   # also add a Start Menu icon
#
# How it works:
#   Claude Code keeps its login + settings in the folder named by the CLAUDE_CONFIG_DIR
#   environment variable. Each account gets its own folder  %USERPROFILE%\.claude-<name>,
#   and the launcher sets CLAUDE_CONFIG_DIR to that folder before starting claude.
param(
    [Parameter(Mandatory = $true)][string]$Name,     # account name, e.g. ali  (used in folder + shortcut name)
    [string]$Letter,                                 # letter on the icon (default: first letter of Name)
    [string]$Color,                                  # icon colour as hex, e.g. #2E9E5B (default: picked from Name)
    [string]$Color2,                                 # optional gradient top colour (default: -Color made lighter)
    [ValidateSet('Cyan','Yellow','Green','Magenta','Red','Blue','White','DarkCyan','DarkYellow','DarkGreen','DarkMagenta')]
    [string]$Accent,                                 # menu highlight colour in the launcher window
    [switch]$StartMenu,                              # also put the shortcut in the Start Menu (removed if not set)
    [string]$WorkingDir = $env:USERPROFILE           # folder the shortcut starts in
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$Typed    = $Name.Trim()
$Name     = $Typed.ToLower()
if ($Name -notmatch '^[a-z0-9_-]+$') { throw "Use only letters, digits, - or _ in -Name (got '$Name')." }
# Keep the user's capitals (HiggsLess) if they typed any, else Title-case it (ali -> Ali)
$Pretty   = if ($Typed -cne $Name) { $Typed } else { (Get-Culture).TextInfo.ToTitleCase($Name) }
if (-not $Letter) { $Letter = $Pretty.Substring(0, 1) }
$Letter   = $Letter.Substring(0, 1).ToUpper()

# Colour palette: [icon top, icon bottom, console accent]
$palette = @(
    @('#4A8DFF', '#1F5FD6', 'Cyan'),     # blue
    @('#F08A5D', '#C8553D', 'Yellow'),   # orange
    @('#3CC47C', '#1E8F55', 'Green'),    # green
    @('#B06CF0', '#7B3FC4', 'Magenta'),  # purple
    @('#F25C7A', '#C2304F', 'Red'),      # pink/red
    @('#2BC0C9', '#168C94', 'DarkCyan')  # teal
)
$pick = $palette[[Math]::Abs(($Name.ToCharArray() | ForEach-Object { [int]$_ } | Measure-Object -Sum).Sum) % $palette.Count]
if ($Color) {
    $base = [Drawing.ColorTranslator]::FromHtml($Color)
    $top  = if ($Color2) { [Drawing.ColorTranslator]::FromHtml($Color2) }
            else { [Drawing.Color]::FromArgb([Math]::Min(255, $base.R + 40), [Math]::Min(255, $base.G + 40), [Math]::Min(255, $base.B + 40)) }
    $bot  = $base
} else {
    $top = [Drawing.ColorTranslator]::FromHtml($pick[0]); $bot = [Drawing.ColorTranslator]::FromHtml($pick[1])
}
if (-not $Accent) { $Accent = $pick[2] }

# ---- 1. Files go in %USERPROFILE%\.local\bin -------------------------------------------------
$BinDir   = Join-Path $env:USERPROFILE '.local\bin'
$IconDir  = Join-Path $BinDir 'icons'
$Launcher = Join-Path $BinDir 'claude-launcher.ps1'
New-Item -ItemType Directory -Force -Path $IconDir | Out-Null
if (-not (Test-Path $Launcher)) {
    $src = Join-Path $PSScriptRoot 'claude-launcher.ps1'
    if (-not (Test-Path $src)) { throw "claude-launcher.ps1 not found next to this script." }
    Copy-Item $src $Launcher
    Write-Host "Installed launcher -> $Launcher"
}

# ---- 2. Separate config folder (this is what keeps the logins apart) ------------------------
$ConfigDir = Join-Path $env:USERPROFILE ".claude-$Name"
New-Item -ItemType Directory -Force -Path $ConfigDir | Out-Null

# ---- 3. Draw the icon (rounded square + letter) and save as multi-size .ico -----------------
function New-IconPng([int]$s) {
    $bmp = New-Object Drawing.Bitmap $s, $s
    $g = [Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'; $g.TextRenderingHint = 'AntiAliasGridFit'; $g.InterpolationMode = 'HighQualityBicubic'
    $r = [int]($s * 0.22); $d = $r * 2; $w = $s - 1
    $path = New-Object Drawing.Drawing2D.GraphicsPath
    $path.AddArc(0, 0, $d, $d, 180, 90); $path.AddArc($w - $d, 0, $d, $d, 270, 90)
    $path.AddArc($w - $d, $w - $d, $d, $d, 0, 90); $path.AddArc(0, $w - $d, $d, $d, 90, 90); $path.CloseFigure()
    $brush = New-Object Drawing.Drawing2D.LinearGradientBrush (New-Object Drawing.Rectangle 0, 0, $s, $s), $top, $bot, 90
    $g.FillPath($brush, $path)
    $font = New-Object Drawing.Font 'Segoe UI', ([float]($s * 0.62)), ([Drawing.FontStyle]::Bold), ([Drawing.GraphicsUnit]::Pixel)
    $fmt = New-Object Drawing.StringFormat; $fmt.Alignment = 'Center'; $fmt.LineAlignment = 'Center'
    $g.DrawString($Letter, $font, [Drawing.Brushes]::White, (New-Object Drawing.RectangleF 0, ([float]($s * 0.02)), $s, $s), $fmt)
    $g.Dispose()
    $ms = New-Object IO.MemoryStream
    $bmp.Save($ms, [Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    , $ms.ToArray()
}
$IconPath = Join-Path $IconDir "claude-$Name.ico"
$sizes = 16, 24, 32, 48, 64, 128, 256
$pngs  = foreach ($s in $sizes) { , (New-IconPng $s) }
$fs = [IO.File]::Create($IconPath); $bw = New-Object IO.BinaryWriter $fs
$bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$sizes.Count)    # ICONDIR header
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {                                         # one ICONDIRENTRY per size
    $px = if ($sizes[$i] -ge 256) { 0 } else { $sizes[$i] }
    $bw.Write([byte]$px); $bw.Write([byte]$px); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([uint16]1); $bw.Write([uint16]32)
    $bw.Write([uint32]$pngs[$i].Length); $bw.Write([uint32]$offset)
    $offset += $pngs[$i].Length
}
foreach ($p in $pngs) { $bw.Write($p) }                                           # PNG image data
$bw.Close()

# ---- 4. Desktop (and optional Start Menu) shortcut --------------------------------------------
$sh = New-Object -ComObject WScript.Shell
function Save-Shortcut([string]$Path) {
    $lnk = $sh.CreateShortcut($Path)
    $lnk.TargetPath       = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
    $lnk.Arguments        = "-NoLogo -NoProfile -ExecutionPolicy Bypass -File `"$Launcher`" $Name $Accent"
    $lnk.WorkingDirectory = $WorkingDir
    $lnk.IconLocation     = "$IconPath,0"
    $lnk.Description      = "Claude Code ($Pretty account)"
    $lnk.Save()
}
$LnkPath = Join-Path ([Environment]::GetFolderPath('Desktop')) "Claude Code - $Pretty.lnk"
Save-Shortcut $LnkPath
$StartLnk = Join-Path ([Environment]::GetFolderPath('Programs')) "Claude Code - $Pretty.lnk"
if ($StartMenu) { Save-Shortcut $StartLnk }
elseif (Test-Path -LiteralPath $StartLnk) { Remove-Item -LiteralPath $StartLnk -Force }

# ---- 5. Remember the settings so "New Claude Account.exe" can edit them later -----------------
$MetaDir = Join-Path $env:USERPROFILE '.local\share\claude-launcher\accounts'
New-Item -ItemType Directory -Force -Path $MetaDir | Out-Null
$hex = { param($c) '#{0:X2}{1:X2}{2:X2}' -f $c.R, $c.G, $c.B }
[pscustomobject]@{
    Name = $Name; Pretty = $Pretty; Letter = $Letter
    Color = (& $hex $bot); Color2 = (& $hex $top); Accent = $Accent; StartMenu = [bool]$StartMenu
} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $MetaDir "$Name.json") -Encoding UTF8

Write-Host ""
Write-Host "Done!" -ForegroundColor Green
Write-Host "  Shortcut : $LnkPath"
if ($StartMenu) { Write-Host "  Start    : $StartLnk" }
Write-Host "  Icon     : $IconPath"
Write-Host "  Config   : $ConfigDir   (this account's login lives here)"
Write-Host ""
Write-Host "Double-click the shortcut, open any chat and type /login to sign in with the $Pretty account."
