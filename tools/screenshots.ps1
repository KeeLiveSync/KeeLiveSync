<#
Erzeugt Screenshots der KeeLiveSync-Dialoge mit Beispieldaten (keine echten Konten oder Datenbanken).
Die Dialoge werden außerhalb des Bildschirms geöffnet, mit Beispielinhalten gefüllt und als PNG gespeichert.
Aufruf (STA nötig): powershell -STA -File tools\screenshots.ps1 [-Culture en-US|de-DE] [-Out docs\screenshots]
Die Bilder landen in <Out>\<Sprache> (en, de).
#>
param(
    [string]$Culture = "en-US",
    [string]$Out = (Join-Path $PSScriptRoot "..\docs\screenshots"),
    [string]$KeePassDir = (Join-Path $env:USERPROFILE "KeeLiveSyncDEV"),
    [string]$Dll = (Join-Path $PSScriptRoot "..\src\KeeLiveSync\bin\Release\net48\KeeLiveSync.dll")
)
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
$null = [Reflection.Assembly]::LoadFrom((Join-Path $KeePassDir "KeePass.exe"))
$asm = [Reflection.Assembly]::LoadFrom((Resolve-Path $Dll))
[Threading.Thread]::CurrentThread.CurrentUICulture = $Culture
[Threading.Thread]::CurrentThread.CurrentCulture = $Culture
$Out = Join-Path $Out ([Globalization.CultureInfo]::GetCultureInfo($Culture).TwoLetterISOLanguageName)
New-Item -ItemType Directory -Force $Out | Out-Null
$F = [Reflection.BindingFlags]"Instance,Static,NonPublic,Public"

function Get-Field($obj, $name) { $obj.GetType().GetField($name, $F).GetValue($obj) }
function Set-Field($obj, $name, $value) { $obj.GetType().GetField($name, $F).SetValue($obj, $value) }
function Pump($ms = 300) { $end = [DateTime]::Now.AddMilliseconds($ms); while ([DateTime]::Now -lt $end) { [Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 20 } }
function Show-Offscreen($form) {
    $form.StartPosition = "Manual"; $form.Location = New-Object Drawing.Point -6000, -6000; $form.ShowInTaskbar = $false
    $form.Show(); Pump 400
}
function Save-Form($form, $name) {
    Pump 200
    $bmp = New-Object Drawing.Bitmap $form.Width, $form.Height
    $form.DrawToBitmap($bmp, (New-Object Drawing.Rectangle 0, 0, $form.Width, $form.Height))
    $file = Join-Path $Out $name
    $bmp.Save($file, [Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    "gespeichert: $file"
}
function New-Item-Drive($name, $folder, $size, $minutesAgo, $by, $owner, $children) {
    $t = $asm.GetType("KeeLiveSync.DriveItem")
    $d = [Activator]::CreateInstance($t, $true)
    $t.GetField("Id").SetValue($d, [guid]::NewGuid().ToString())
    $t.GetField("Name").SetValue($d, $name)
    $t.GetField("IsFolder").SetValue($d, $folder)
    $t.GetField("Size").SetValue($d, [long]$size)
    $t.GetField("ChildCount").SetValue($d, [int]$children)
    $t.GetField("Modified").SetValue($d, [DateTime]::Now.AddMinutes(-$minutesAgo))
    $t.GetField("ModifiedBy").SetValue($d, $by)
    $t.GetField("OwnerName").SetValue($d, $owner)
    $d
}
$Text = $asm.GetType("KeeLiveSync.Text")
function T($de, $en) { $Text.GetMethods($F) | Where-Object { $_.Name -eq "T" -and $_.GetParameters().Count -eq 2 } | ForEach-Object { $_.Invoke($null, @($de, $en)) } }
function Ago($dt) { $Text.GetMethod("Ago", $F).Invoke($null, @($dt)) }
function Plural($n, $d1, $dn, $e1, $en) { $Text.GetMethod("Plural", $F).Invoke($null, @([long]$n, $d1, $dn, $e1, $en)) }
$Theme = $asm.GetType("KeeLiveSync.UI.Theme")
function Avatar($initials, $size) { $Theme.GetMethod("Avatar", $F).Invoke($null, @($initials, [int]$size)) }

# SyncEngine-Platzhalter (die Dialoge lesen nur die Liste offener Sitzungen)
$engType = $asm.GetType("KeeLiveSync.SyncEngine")
$engine = [Runtime.Serialization.FormatterServices]::GetUninitializedObject($engType)
foreach ($fld in $engType.GetFields($F)) {
    if ($fld.FieldType.IsGenericType -and $fld.GetValue($engine) -eq $null) { try { $fld.SetValue($engine, [Activator]::CreateInstance($fld.FieldType)) } catch {} }
}

function Set-DemoAccount($form) {
    Set-Field $form "_loadToken" ((Get-Field $form "_loadToken") + 1000)
    (Get-Field $form "_accountName").Text = "Alex Morgan"
    (Get-Field $form "_accountMail").Text = "alex.morgan@example.com"
    $av = Get-Field $form "_avatar"; $av.Image = Avatar "AM" $av.Width
    (Get-Field $form "_busy").Visible = $false
}

# 1) Öffnen-Dialog: Mein OneDrive
$open = $asm.GetType("KeeLiveSync.UI.OpenForm").GetConstructors($F)[0].Invoke(@($engine))
Show-Offscreen $open
Set-DemoAccount $open
(Get-Field $open "_crumb").Text = "OneDrive  ›  Family"
$list = Get-Field $open "_list"
$list.Items.Clear()
$demo = @(
    (New-Item-Drive "Archive" $true 0 4000 "" "" 3),
    (New-Item-Drive "Shared with Sam" $true 0 900 "" "" 2),
    (New-Item-Drive "Family.kdbx" $false 48211 5 "Sam Morgan" "" 0),
    (New-Item-Drive "Home office.kdbx" $false 23552 1440 "Alex Morgan" "" 0)
)
foreach ($i in $demo) {
    $lvi = New-Object Windows.Forms.ListViewItem($i.Name, $(if ($i.IsFolder) { "folder" } else { "kdbx" }))
    $lvi.Tag = $i
    $when = Ago $i.Modified
    if (-not $i.IsFolder) { $when += " · " + $i.ModifiedBy.Split(' ')[0] }
    [void]$lvi.SubItems.Add($when)
    [void]$lvi.SubItems.Add($(if ($i.IsFolder) { Plural $i.ChildCount "{0} Element" "{0} Elemente" "{0} item" "{0} items" } else { "{0:0.#} KB" -f ($i.Size / 1024) }))
    if (-not $i.IsFolder) { $lvi.Font = $Theme.GetMethod("SemiboldFont", $F).Invoke($null, @([single]9.75)) }
    [void]$list.Items.Add($lvi)
}
(Get-Field $open "_empty").Visible = $false
$list.Items[2].Selected = $true
(Get-Field $open "_open").Enabled = $true
(Get-Field $open "_status").Text = Plural 2 "{0} Datenbank in diesem Ordner" "{0} Datenbanken in diesem Ordner" "{0} database in this folder" "{0} databases in this folder"
Save-Form $open "open-onedrive.png"

# 2) Öffnen-Dialog: Freigabelink (PowerShell wertet „ und “ als Anführungszeichen, deshalb “ als [char]0x201C)
$open.GetType().GetMethod("ShowPage", $F).Invoke($open, @($false))
$shared = New-Item-Drive "Family.kdbx" $false 48211 5 "Sam Morgan" "Sam Morgan" 0
$open.GetType().GetMethod("ShowLinkChip", $F).Invoke($open, @("https://1drv.ms/u/c/0a1b2c3d4e5f6a7b/EXAMPLEexampleEXAMPLE", $shared))
(Get-Field $open "_linkCardTitle").Text = "Family.kdbx"
(Get-Field $open "_linkCardInfo").Text = (T "geteilt von Sam Morgan" "shared by Sam Morgan") + "  ·  " + (T "geändert " "modified ") + (Ago $shared.Modified) + "  ·  47.1 KB"
(Get-Field $open "_linkCard").Visible = $true
(Get-Field $open "_open").Enabled = $true
(Get-Field $open "_status").Text = T ('Gefunden – mit „Öffnen' + [char]0x201C + ' verknüpfen.') 'Found – press "Open" to link it.'
Save-Form $open "open-shared-link.png"
$open.Close()

# 2b) Freigabelink aus dem OneDrive einer Organisation mit privatem Konto: Gast-Anmeldung
$open = $asm.GetType("KeeLiveSync.UI.OpenForm").GetConstructors($F)[0].Invoke(@($engine))
Show-Offscreen $open
Set-DemoAccount $open
$open.GetType().GetMethod("ShowPage", $F).Invoke($open, @($false))
(Get-Field $open "_linkBox").Text = "https://contoso-my.sharepoint.com/:f:/g/personal/team_contoso_example/EXAMPLEexample"
$msg = (T ('Dieser Link gehört zu einem OneDrive einer Organisation (Microsoft 365). Mit dem privaten Konto „{0}' + [char]0x201C + ' lässt er sich nur als Gast dieser Organisation öffnen.') 'This link belongs to an organization''s OneDrive (Microsoft 365). With the personal account "{0}" it can only be opened as a guest of that organization.').Replace("{0}", "alex.morgan@example.com")
$open.GetType().GetMethod("ShowError", $F).Invoke($open, @($msg))
$guestBtn = Get-Field $open "_linkGuest"
$guestBtn.Text = (T "Als Gast bei {0} anmelden" "Sign in as a guest at {0}").Replace("{0}", "Contoso")
$guestBtn.Visible = $true; $guestBtn.BringToFront()
Save-Form $open "open-guest.png"
$open.Close()

# 3) Optionen, Reiter „Datenbanken“ (Beispiel-Verknüpfungen; _filling verhindert, dass Haken in links.json landen)
$opt = $asm.GetType("KeeLiveSync.UI.OptionsForm").GetConstructors($F)[0].Invoke(@($engine, $null, $null))
Set-Field $opt "_filling" $true
Show-Offscreen $opt
$acc = Get-Field $opt "_accounts"
$acc.Items.Clear(); $acc.SmallImageList.Images.Clear()
$linkType = $asm.GetType("KeeLiveSync.Link")
$links = Get-Field $opt "_links"
$links.Items.Clear()
$guest = (T "{0} · Gast bei {1}" "{0} · guest at {1}").Replace("{0}", "alex.morgan@example.com").Replace("{1}", "Contoso")
foreach ($row in @(@("Family.kdbx", 1, $true, $true, "alex.morgan@example.com"), @("Team.kdbx", 25, $true, $true, $guest), @("Home office.kdbx", 180, $false, $false, "alex.morgan@example.com"))) {
    $l = [Activator]::CreateInstance($linkType, $true)
    $linkType.GetProperty("Name").SetValue($l, $row[0])
    $linkType.GetProperty("StartOpen").SetValue($l, [Nullable[bool]]$row[2])
    $linkType.GetProperty("HelloUnlock").SetValue($l, $row[3])
    $lvi = New-Object Windows.Forms.ListViewItem($row[0])
    $lvi.Tag = $l
    $lvi.Checked = $row[2]
    [void]$lvi.SubItems.Add($row[4])
    [void]$lvi.SubItems.Add($(if ($row[3]) { T "an" "On" } else { T "aus" "Off" }))
    [void]$lvi.SubItems.Add((Ago ([DateTime]::Now.AddMinutes(-$row[1]))))
    [void]$links.Items.Add($lvi)
}
$links.Items[0].Selected = $true
$opt.GetType().GetMethod("UpdateLinkHelp", $F).Invoke($opt, $null)
$opt.GetType().GetMethod("UpdateLinkButtons", $F).Invoke($opt, $null)
$tabs = $opt.Controls | Where-Object { $_ -is [Windows.Forms.TabControl] } | Select-Object -First 1
$tabs.SelectedIndex = 1
Pump 300
Save-Form $opt "options.png"
$opt.Close()

# 4) Einblendung bei übernommenen Änderungen + Statusanzeige
$host1 = New-Object Windows.Forms.Form
$host1.Size = New-Object Drawing.Size 560, 220; $host1.BackColor = [Drawing.Color]::FromArgb(240, 240, 240)
Show-Offscreen $host1
$toastTitle = (T 'Änderungen von {0} · {1}' 'Changes by {0} · {1}').Replace("{0}", "Sam Morgan").Replace("{1}", "Family.kdbx")
$toastBody = ((T 'Neu: {0}' 'New: {0}').Replace("{0}", "Electricity")) + "`n" + ((T 'Geändert: {0}' 'Changed: {0}').Replace("{0}", "Amazon, Bank")) + "`n" + ((T 'Gelöscht: {0}' 'Deleted: {0}').Replace("{0}", "Old Wi-Fi"))
$toast = ($asm.GetType("KeeLiveSync.UI.Toast").GetMethods($F) | Where-Object { $_.Name -eq "Show" -and $_.IsStatic -and $_.GetParameters().Count -eq 6 }).Invoke($null, [object[]]@($host1.PSObject.BaseObject, $toastTitle, $toastBody, (T "Zeigen" "Show"), $null, [int]0))
Pump 300
Save-Form $toast "notification.png"
$toast.Close(); $host1.Close()

$host2 = New-Object Windows.Forms.Form
$host2.Size = New-Object Drawing.Size 520, 80
$strip = New-Object Windows.Forms.StatusStrip
$strip.Items.Add((New-Object Windows.Forms.ToolStripStatusLabel((T "1 von 84 ausgewählt" "1 of 84 selected")))) | Out-Null
$ready = New-Object Windows.Forms.ToolStripStatusLabel((T "Bereit." "Ready.")); $ready.Spring = $true; $ready.TextAlign = "MiddleLeft"
$strip.Items.Add($ready) | Out-Null
$state = [Enum]::Parse($asm.GetType("KeeLiveSync.SyncState"), "Synced")
$color = $Theme.GetMethod("StateColor", $F).Invoke($null, @($state, $true))
$icon = $Theme.GetMethod("StatusIcon", $F).Invoke($null, @([int]16, $color, $false))
$badge = New-Object Windows.Forms.ToolStripStatusLabel(((T "Live · synchron" "Live · in sync") + "  ▾"), $icon)
$strip.Items.Add($badge) | Out-Null
$host2.Controls.Add($strip)
Show-Offscreen $host2
$bmp = New-Object Drawing.Bitmap $strip.Width, $strip.Height
$strip.DrawToBitmap($bmp, (New-Object Drawing.Rectangle 0, 0, $strip.Width, $strip.Height))
$bmp.Save((Join-Path $Out "status-bar.png"), [Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
"gespeichert: " + (Join-Path $Out "status-bar.png")
$host2.Close()

# 5) Menü der Statusanzeige mit neuer Version
$host3 = New-Object Windows.Forms.Form
$host3.Size = New-Object Drawing.Size 400, 300
Show-Offscreen $host3
$menu = New-Object Windows.Forms.ContextMenuStrip
$bold = $Theme.GetMethod("SemiboldFont", $F).Invoke($null, @([single]9))
$it = $menu.Items.Add((T "Auf Version {0} aktualisieren …" "Update to version {0} …").Replace("{0}", "0.6.0")); $it.Font = $bold
[void]$menu.Items.Add((T "Neuerungen in Version {0}" "What's new in version {0}").Replace("{0}", "0.6.0"))
[void]$menu.Items.Add((New-Object Windows.Forms.ToolStripSeparator))
[void]$menu.Items.Add((T "Jetzt abgleichen" "Sync now"))
[void]$menu.Items.Add((T "Letzte Änderungen" "Recent changes"))
[void]$menu.Items.Add((T "Protokoll öffnen" "Open log"))
[void]$menu.Items.Add((New-Object Windows.Forms.ToolStripSeparator))
[void]$menu.Items.Add((T "Aus der Cloud öffnen …" "Open from the cloud …"))
[void]$menu.Items.Add((T "KeeLiveSync-Optionen …" "KeeLiveSync options …"))
$menu.Show((New-Object Drawing.Point -5000, -5000)); Pump 300
$bmp = New-Object Drawing.Bitmap $menu.Width, $menu.Height
$menu.DrawToBitmap($bmp, (New-Object Drawing.Rectangle 0, 0, $menu.Width, $menu.Height))
$bmp.Save((Join-Path $Out "status-menu.png"), [Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
"gespeichert: " + (Join-Path $Out "status-menu.png")
$menu.Close()

# 6) Einblendung nach einem Update
$toast = ($asm.GetType("KeeLiveSync.UI.Toast").GetMethods($F) | Where-Object { $_.Name -eq "Show" -and $_.IsStatic -and $_.GetParameters().Count -eq 6 }).Invoke($null, [object[]]@($host3.PSObject.BaseObject, (T "KeeLiveSync wurde aktualisiert" "KeeLiveSync was updated"), (T "Version {0} ist installiert." "Version {0} is installed.").Replace("{0}", "0.6.0"), (T "Neuerungen" "What's new"), $Theme.GetField("Ok", $F).GetValue($null), [int]0))
Pump 300
Save-Form $toast "update-notice.png"
$toast.Close(); $host3.Close()
