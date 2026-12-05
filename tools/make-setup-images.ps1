<#
Erzeugt die Bilder des Setups aus dem Logo des Plugins (Theme.Logo), damit Setup und Plugin gleich aussehen:
- installer/keelivesync.ico          Symbol der Setup-EXE (16–256 px, PNG im ICO-Container)
- installer/wizard-<B>x<H>.png       großes Bild links (Start-/Endseite): Logo und Name auf heller Akzentfläche
- installer/wizard-small-<N>.png     kleines Bild oben rechts auf den übrigen Seiten: Logo, transparent
Größen nach der Inno-Setup-Hilfe (ab 6.6.0) für 100 %, 150 % und 200 % Anzeigegröße; Inno wählt die passende.
Aufruf (nach einem Build): .\tools\make-setup-images.ps1 [-Dll <KeeLiveSync.dll>] [-KeePass <Ordner mit KeePass.exe>]
#>
param(
    [string]$Dll = (Join-Path $PSScriptRoot "..\src\KeeLiveSync\bin\Debug\net48\KeeLiveSync.dll"),
    [string]$KeePass = (Join-Path $env:USERPROFILE "KeeLiveSyncDEV"),
    [string]$OutDir = (Join-Path $PSScriptRoot "..\installer")
)
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing, System.Windows.Forms
# Theme verweist auf KeePass-Typen; KeePass.exe muss vorher geladen sein
[Reflection.Assembly]::LoadFrom((Join-Path $KeePass "KeePass.exe")) | Out-Null
$asm = [Reflection.Assembly]::LoadFrom((Resolve-Path $Dll))
$theme = $asm.GetType("KeeLiveSync.UI.Theme")
$flags = [Reflection.BindingFlags]"Static,NonPublic,Public"
$logo = $theme.GetMethod("Logo", $flags)
$accent = $theme.GetField("Accent", $flags).GetValue($null)
$accentSoft = $theme.GetField("AccentSoft", $flags).GetValue($null)
$OutDir = [IO.Path]::GetFullPath($OutDir)

function Get-Logo([int]$size) { $logo.Invoke($null, @($size)) }

# Symbol
$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$images = foreach ($s in $sizes) {
    $bmp = Get-Logo $s
    $ms = New-Object IO.MemoryStream
    $bmp.Save($ms, [Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    , $ms.ToArray()
}
$fs = [IO.File]::Create((Join-Path $OutDir "keelivesync.ico"))
$w = New-Object IO.BinaryWriter $fs
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]
    $w.Write([byte]($(if ($s -ge 256) { 0 } else { $s })))
    $w.Write([byte]($(if ($s -ge 256) { 0 } else { $s })))
    $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$images[$i].Length); $w.Write([uint32]$offset)
    $offset += $images[$i].Length
}
foreach ($img in $images) { $w.Write($img) }
$w.Close()

# Großes Bild: Logo im oberen Drittel, darunter der Name, auf heller Akzentfläche
foreach ($size in @(@(202, 386), @(336, 643), @(430, 824))) {
    $bw = $size[0]; $bh = $size[1]
    $bmp = New-Object Drawing.Bitmap $bw, $bh
    $g = [Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = "AntiAlias"; $g.InterpolationMode = "HighQualityBicubic"; $g.TextRenderingHint = "AntiAliasGridFit"
    $g.Clear($accentSoft)
    $ls = [int]($bw * 0.46)
    $mark = Get-Logo $ls
    $top = [int]($bh * 0.30)
    $g.DrawImage($mark, [int](($bw - $ls) / 2), $top, $ls, $ls)
    $mark.Dispose()
    $font = New-Object Drawing.Font "Segoe UI Semibold", ([single]($bw * 0.085)), ([Drawing.FontStyle]::Regular), ([Drawing.GraphicsUnit]::Pixel)
    $brush = New-Object Drawing.SolidBrush $accent
    $fmt = New-Object Drawing.StringFormat; $fmt.Alignment = "Center"
    $g.DrawString("KeeLiveSync", $font, $brush, (New-Object Drawing.RectangleF 0, ($top + $ls + $bw * 0.06), $bw, ($bw * 0.2)), $fmt)
    $font.Dispose(); $brush.Dispose(); $g.Dispose()
    $bmp.Save((Join-Path $OutDir "wizard-${bw}x${bh}.png"), [Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
}

# Kleines Bild: nur das Logo, transparent, mit etwas Rand
foreach ($n in 58, 97, 124) {
    $bmp = New-Object Drawing.Bitmap $n, $n
    $g = [Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = "AntiAlias"; $g.InterpolationMode = "HighQualityBicubic"
    $g.Clear([Drawing.Color]::Transparent)
    $ls = [int]($n * 0.86)
    $mark = Get-Logo $ls
    $g.DrawImage($mark, [int](($n - $ls) / 2), [int](($n - $ls) / 2), $ls, $ls)
    $mark.Dispose(); $g.Dispose()
    $bmp.Save((Join-Path $OutDir "wizard-small-$n.png"), [Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
}
"Bilder geschrieben nach $OutDir"
