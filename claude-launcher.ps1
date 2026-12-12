# Claude Code launcher - pick a project with the arrow keys
# Usage: claude-launcher.ps1 [account]    e.g. work / personal
#
#   Up/Down     move            Type letters   search projects
#   Paste or type a full folder path (e.g. D:\Projects\MyApp) to open the AI there
#   Enter       start new chat  Right / Tab    more options (continue, old chats, open folder)
#   Esc         clear search / quit
param([string]$Account, [string]$Color)   # Color = optional console color, e.g. Green

# ==== Settings ===============================================================
# Project folders are listed from every folder in $Roots; new projects go in the first one.
# These are only the defaults: your own choice lives in
#   %USERPROFILE%\.local\share\claude-launcher\settings.json
# (use "Project folders..." in New Claude Account.exe, or edit that file). Updating the kit never touches it.
$Roots      = @(Join-Path $env:USERPROFILE 'ClaudeProjects')
$GeneralDir = $null                                          # 'General chat' runs here (empty = first root)
$SettingsFile = Join-Path $env:USERPROFILE '.local\share\claude-launcher\settings.json'
if (Test-Path -LiteralPath $SettingsFile) {
    try {
        $s = Get-Content -LiteralPath $SettingsFile -Raw -Encoding UTF8 | ConvertFrom-Json
        $list = @($s.ProjectFolders | Where-Object { $_ -and $_.Trim() })
        if ($list.Count) { $Roots = $list }
        if ($s.GeneralChatFolder -and $s.GeneralChatFolder.Trim()) { $GeneralDir = $s.GeneralChatFolder.Trim() }
    } catch { }
}
$Roots = @($Roots | ForEach-Object { $r = $_.Trim(); if ($r.Length -gt 3) { $r.TrimEnd('\') } else { $r } } | Select-Object -Unique)
$Root  = $Roots[0]                                           # '+ New project' creates folders here
if (-not $GeneralDir) { $GeneralDir = $Root }
# Find claude.exe (native installer, winget or npm) - or set the full path yourself
$Claude = @((Join-Path $env:USERPROFILE '.local\bin\claude.exe'),
             (Join-Path $env:LOCALAPPDATA 'Microsoft\WinGet\Links\claude.exe'),
             (Join-Path $env:APPDATA 'npm\claude.cmd')) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $Claude) { $c = Get-Command claude -ErrorAction SilentlyContinue; $Claude = if ($c) { $c.Source } else { 'claude.exe' } }
# =============================================================================

if ($Account) {
    $env:CLAUDE_CONFIG_DIR = Join-Path $env:USERPROFILE ".claude-$Account"
    $Title = 'Claude Code - ' + (Get-Culture).TextInfo.ToTitleCase($Account.ToLower())
} else {
    $Title = 'Claude Code'
}

$Accent = 'Magenta'
if ($Color) { $Accent = $Color }

$StateDir   = Join-Path $env:USERPROFILE '.local\share\claude-launcher'
$StateName  = if ($Account) { $Account.ToLower() } else { 'default' }
$RecentFile = Join-Path $StateDir "recent-$StateName.txt"

# ---- Recently used projects -------------------------------------------------
function Get-Recent {
    $map = @{}
    if (Test-Path -LiteralPath $RecentFile) {
        foreach ($line in (Get-Content -LiteralPath $RecentFile -Encoding UTF8)) {
            $parts = $line -split '\|', 2
            if ($parts.Count -ne 2) { continue }
            $t = [datetime]::MinValue
            if ([datetime]::TryParse($parts[0], [Globalization.CultureInfo]::InvariantCulture,
                    [Globalization.DateTimeStyles]::RoundtripKind, [ref]$t)) {
                $map[$parts[1]] = $t
            }
        }
    }
    $map
}

function Save-Recent([string]$Path) {
    try {
        $map = Get-Recent
        $map[$Path] = Get-Date
        if (-not (Test-Path -LiteralPath $StateDir)) { New-Item -ItemType Directory -Path $StateDir -Force | Out-Null }
        $lines = $map.GetEnumerator() | Sort-Object Value -Descending |
                 ForEach-Object { '{0}|{1}' -f $_.Value.ToString('o'), $_.Key }
        Set-Content -LiteralPath $RecentFile -Value $lines -Encoding UTF8
    } catch { }
}

function Format-Ago($When) {
    if (-not $When) { return '' }
    $span = (Get-Date) - $When
    if ($span.TotalMinutes -lt 1) { return 'just now' }
    if ($span.TotalHours   -lt 1) { return '{0} min ago' -f [Math]::Floor($span.TotalMinutes) }
    if ($span.TotalDays    -lt 1) { return '{0} h ago'   -f [Math]::Floor($span.TotalHours) }
    if ($span.TotalDays    -lt 2) { return 'yesterday' }
    if ($span.TotalDays    -lt 30) { return '{0} days ago' -f [Math]::Floor($span.TotalDays) }
    return $When.ToString('d MMM yyyy')
}

# ---- Menu items -------------------------------------------------------------
# A typed / pasted full path (D:\..., \\server\...) -> item that opens the AI in that folder
function Get-PathItem([string]$Text) {
    $p = $Text.Trim().Trim('"', "'").Trim()
    if ($p -notmatch '^([A-Za-z]:[\\/]|\\\\)') { return $null }
    try { $p = [IO.Path]::GetFullPath($p) } catch { return $null }
    if ($p.Length -gt 3) { $p = $p.TrimEnd('\') }
    if (Test-Path -LiteralPath $p -PathType Leaf) { $p = [IO.Path]::GetDirectoryName($p) }   # pasted a file -> its folder
    $name = [IO.Path]::GetFileName($p)
    if (-not $name) { $name = $p }
    if (Test-Path -LiteralPath $p -PathType Container) {
        return [pscustomobject]@{ Kind = 'folder'; Label = $name; Path = $p; When = $null; Info = $p }
    }
    [pscustomobject]@{ Kind = 'newdir'; Label = "+ Create folder `"$name`""; Path = $p; When = $null; Info = "not found - Enter creates $p" }
}

function Get-Items([string]$Filter) {
    $recent = Get-Recent
    $multi = $Roots.Count -gt 1
    $projects = @(foreach ($r in $Roots) {
        $rootName = [IO.Path]::GetFileName($r); if (-not $rootName) { $rootName = $r }
        Get-ChildItem -LiteralPath $r -Directory -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -ne '$HOME' -and -not $_.Name.StartsWith('.') } |
        ForEach-Object {
            $when = $_.LastWriteTime
            if ($recent.ContainsKey($_.FullName) -and $recent[$_.FullName] -gt $when) { $when = $recent[$_.FullName] }
            $info = if ($multi) { '{0,-12} {1}' -f (Format-Ago $when), $rootName } else { Format-Ago $when }
            [pscustomobject]@{ Kind = 'project'; Label = $_.Name; Path = $_.FullName; When = $when; Info = $info }
        }
    })
    # Folders outside the project roots that were opened by path before
    foreach ($e in $recent.GetEnumerator()) {
        $p = $e.Key
        if ($p -eq $GeneralDir -or $Roots -contains [IO.Path]::GetDirectoryName($p)) { continue }
        if (-not (Test-Path -LiteralPath $p -PathType Container)) { continue }
        $name = [IO.Path]::GetFileName($p)
        if (-not $name) { $name = $p }
        $projects += [pscustomobject]@{ Kind = 'folder'; Label = $name; Path = $p; When = $e.Value;
                                        Info = ('{0,-12} {1}' -f (Format-Ago $e.Value), [IO.Path]::GetDirectoryName($p)) }
    }
    $projects = @($projects | Sort-Object When -Descending)

    $general = [pscustomobject]@{ Kind = 'general'; Label = 'General chat'; Path = $GeneralDir; When = $null; Info = "not tied to a project" }
    $f = $Filter.Trim()

    $pathItem = Get-PathItem $f
    if ($pathItem) { return ,@($pathItem) }

    $items = @()
    if (-not $f) {
        $items += $general
        $items += $projects
        $items += [pscustomobject]@{ Kind = 'new'; Label = '+ New project'; Path = $null; When = $null; Info = "create a folder in $Root" }
    } else {
        if ('General chat'.IndexOf($f, [StringComparison]::OrdinalIgnoreCase) -ge 0) { $items += $general }
        $items += @($projects | Where-Object { $_.Label.IndexOf($f, [StringComparison]::OrdinalIgnoreCase) -ge 0 -or
                                               ($_.Kind -eq 'folder' -and $_.Path.IndexOf($f, [StringComparison]::OrdinalIgnoreCase) -ge 0) })
        $items += [pscustomobject]@{ Kind = 'new'; Label = "+ New project `"$f`""; Path = $null; Name = $f; When = $null; Info = 'create it and start a chat' }
    }
    $items
}

# ---- Drawing ----------------------------------------------------------------
function Write-Row([string]$Text = '', [ConsoleColor]$Fg = 'Gray', $Bg = $null) {
    $w = [Math]::Max(20, [Console]::WindowWidth - 1)
    if ($Text.Length -gt $w) { $Text = $Text.Substring(0, $w - 1) + '~' }
    $Text = $Text.PadRight($w)
    if ($null -ne $Bg) { Write-Host $Text -ForegroundColor $Fg -BackgroundColor $Bg }
    else { Write-Host $Text -ForegroundColor $Fg }
}

# Generic arrow-key list. Returns @{ Action = 'enter' | 'more' | 'back'; Item; Index; Filter }
function Select-Item {
    param(
        [string]$Heading,
        [scriptblock]$GetItems,
        [string]$Footer,
        [switch]$Searchable,
        [int]$Start = 0,
        [string]$Filter = ''
    )
    $items  = @(& $GetItems $Filter)
    $sel    = $Start
    $scroll = 0
    Clear-Host
    $lastW = [Console]::WindowWidth; $lastH = [Console]::WindowHeight

    while ($true) {
        $W = [Console]::WindowWidth; $H = [Console]::WindowHeight
        if ($W -ne $lastW -or $H -ne $lastH) { Clear-Host; $lastW = $W; $lastH = $H }

        $count = $items.Count
        if ($count -eq 0) { $sel = 0 } else { $sel = [Math]::Max(0, [Math]::Min($sel, $count - 1)) }
        $rows = [Math]::Max(3, $H - 8)
        if ($sel -lt $scroll) { $scroll = $sel }
        if ($sel -ge $scroll + $rows) { $scroll = $sel - $rows + 1 }
        $scroll = [Math]::Max(0, [Math]::Min($scroll, $count - $rows))

        try { [Console]::CursorVisible = $false } catch { }
        [Console]::SetCursorPosition(0, 0)
        Write-Row
        Write-Row "  $Heading" $Accent
        if ($Searchable) {
            if ($Filter) { Write-Row "  Search: $Filter" 'White' }
            else         { Write-Row '  Type to search...' 'DarkGray' }
        } else { Write-Row }
        Write-Row

        for ($i = 0; $i -lt $rows; $i++) {
            $n = $scroll + $i
            if ($n -lt $count) {
                $it   = $items[$n]
                $text = '{0,-30} {1}' -f $it.Label, $it.Info
                if ($n -eq $sel) { Write-Row "  > $text " 'Black' $Accent }
                else {
                    $fg = 'Gray'
                    if ($it.Kind -eq 'general') { $fg = 'White' }
                    elseif ($it.Kind -eq 'new' -or $it.Kind -eq 'newdir') { $fg = 'Green' }
                    Write-Row "    $text" $fg
                }
            } elseif ($i -eq 0 -and $count -eq 0) {
                Write-Row '    (nothing matches)' 'DarkGray'
            } else { Write-Row }
        }

        $more = ''
        if ($scroll + $rows -lt $count) { $more = '   (more below)' }
        Write-Row $more 'DarkGray'
        Write-Row "  $Footer" 'DarkGray'

        $k   = [Console]::ReadKey($true)
        $key = $k.Key
        $refresh = $false

        if     ($key -eq 'UpArrow')   { if ($count) { $sel = ($sel - 1 + $count) % $count } }
        elseif ($key -eq 'DownArrow') { if ($count) { $sel = ($sel + 1) % $count } }
        elseif ($key -eq 'PageUp')    { $sel -= $rows }
        elseif ($key -eq 'PageDown')  { $sel += $rows }
        elseif ($key -eq 'Home')      { $sel = 0 }
        elseif ($key -eq 'End')       { $sel = $count - 1 }
        elseif ($key -eq 'Enter') {
            if ($count) { return @{ Action = 'enter'; Item = $items[$sel]; Index = $sel; Filter = $Filter } }
        }
        elseif ($key -eq 'RightArrow' -or $key -eq 'Tab') {
            if ($count) { return @{ Action = 'more'; Item = $items[$sel]; Index = $sel; Filter = $Filter } }
        }
        elseif ($key -eq 'LeftArrow') {
            if (-not $Searchable) { return @{ Action = 'back' } }
        }
        elseif ($key -eq 'Escape') {
            if ($Searchable -and $Filter) { $Filter = ''; $refresh = $true }
            else { return @{ Action = 'back' } }
        }
        elseif ($key -eq 'Backspace') {
            if ($Searchable -and $Filter) { $Filter = $Filter.Substring(0, $Filter.Length - 1); $refresh = $true }
        }
        elseif ($Searchable -and $key -eq 'V' -and ($k.Modifiers -band [ConsoleModifiers]::Control)) {
            try { $clip = Get-Clipboard -Raw } catch { $clip = '' }
            if ($clip) { $Filter += ($clip -replace '[\r\n\t]', ''); $refresh = $true }
        }
        elseif ($Searchable -and -not [char]::IsControl($k.KeyChar)) {
            $Filter += $k.KeyChar; $refresh = $true
        }
        elseif (-not $Searchable -and $k.KeyChar -match '^[1-9]$') {
            $n = [int]"$($k.KeyChar)" - 1
            if ($n -lt $count) { return @{ Action = 'enter'; Item = $items[$n]; Index = $n; Filter = $Filter } }
        }

        if ($refresh) { $items = @(& $GetItems $Filter); $sel = 0; $scroll = 0 }
    }
}

# ---- Running Claude ---------------------------------------------------------
function Wait-AnyKey([string]$Message = 'Press any key to go back to the menu...') {
    Write-Host ''
    Write-Host "  $Message" -ForegroundColor DarkGray
    [void][Console]::ReadKey($true)
}

function Start-Claude([string]$Dir, [string]$Label, [string[]]$ClaudeArgs = @()) {
    try { [Console]::CursorVisible = $true } catch { }
    Clear-Host
    if (-not (Test-Path -LiteralPath $Claude)) {
        Write-Host "  Claude not found at '$Claude'." -ForegroundColor Red
        Write-Host '  Edit $Claude at the top of claude-launcher.ps1.' -ForegroundColor Red
        Wait-AnyKey
        return
    }
    if (-not (Test-Path -LiteralPath $Dir)) { New-Item -ItemType Directory -Path $Dir | Out-Null }
    Save-Recent $Dir
    $Host.UI.RawUI.WindowTitle = "$Title - $Label"
    $code = 0
    Push-Location -LiteralPath $Dir
    try {
        Write-Host "  Starting Claude Code in $Dir ..." -ForegroundColor $Accent
        Write-Host ''
        & $Claude @ClaudeArgs
        $code = $LASTEXITCODE
    } finally {
        Pop-Location
        $Host.UI.RawUI.WindowTitle = $Title
    }
    if ($code -ne 0) {
        Write-Host ''
        Write-Host "  Claude stopped with an error (code $code)." -ForegroundColor Red
        Wait-AnyKey
    }
}

function New-Project([string]$Name) {
    if (-not $Name) {
        try { [Console]::CursorVisible = $true } catch { }
        Clear-Host
        Write-Host ''
        Write-Host "  $Title - New project" -ForegroundColor $Accent
        Write-Host ''
        $Name = (Read-Host '  Project name (leave empty to cancel)').Trim()
        if (-not $Name) { return }
    }
    if ($Name.IndexOfAny([IO.Path]::GetInvalidFileNameChars()) -ge 0) {
        Clear-Host
        Write-Host ''
        Write-Host "  '$Name' can't be used as a folder name (no \ / : * ? `" < > |)." -ForegroundColor Red
        Wait-AnyKey
        return
    }
    $path = Join-Path $Root $Name
    Start-Claude $path $Name
}

# ---- Main loop --------------------------------------------------------------
$Host.UI.RawUI.WindowTitle = $Title
$mainFooter = 'Up/Down move   Enter new chat   Right more options   type to search or paste a path   Esc quit'
$optFooter  = 'Up/Down move   Enter choose   1-4 quick pick   Left/Esc back'
$sel = 0
$filter = ''

try {
    while ($true) {
        $r = Select-Item -Heading $Title -Searchable -Footer $mainFooter -Start $sel -Filter $filter `
                         -GetItems { param($f) Get-Items $f }
        if ($r.Action -eq 'back') { break }
        $item = $r.Item

        # Default for next time: back at the top with no search
        $sel = 0; $filter = ''

        if ($item.Kind -eq 'new') { New-Project $item.Name; continue }

        $mode = 'new'
        if ($r.Action -eq 'more') {
            $opts = @(
                [pscustomobject]@{ Label = '1  New chat';           Info = 'start fresh';                  Mode = 'new' }
                [pscustomobject]@{ Label = '2  Continue last chat'; Info = 'pick up where you left off';   Mode = 'continue' }
                [pscustomobject]@{ Label = '3  Choose an old chat'; Info = 'list earlier chats';           Mode = 'resume' }
                [pscustomobject]@{ Label = '4  Open folder';        Info = 'in File Explorer';             Mode = 'explorer' }
            )
            $o = Select-Item -Heading "$Title  >  $($item.Label)" -Footer $optFooter `
                             -GetItems { $opts }.GetNewClosure()
            if ($o.Action -eq 'back') { $sel = $r.Index; $filter = $r.Filter; continue }
            $mode = $o.Item.Mode
        }

        switch ($mode) {
            'explorer' { Start-Process explorer.exe -ArgumentList "`"$($item.Path)`""; $sel = $r.Index; $filter = $r.Filter }
            'continue' { Start-Claude $item.Path $item.Label @('--continue') }
            'resume'   { Start-Claude $item.Path $item.Label @('--resume') }
            default    { Start-Claude $item.Path $item.Label }
        }
    }
} finally {
    try { [Console]::CursorVisible = $true } catch { }
    Clear-Host
}
