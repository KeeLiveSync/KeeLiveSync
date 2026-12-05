<#
Erzeugt installer/keelivesync.ico (Symbol des Setups) aus dem Logo des Plugins (Theme.Logo), damit Setup und
Plugin gleich aussehen. Größen 16–256 px, jede als PNG im ICO-Container.
Aufruf (nach einem Build): .\tools\make-icon.ps1 [-Dll src\KeeLiveSync\bin\Debug\net48\KeeLiveSync.dll] [-KeePass <Ordner mit KeePass.exe>]
#>
param(
    [string]$Dll = (Join-Path $PSScriptRoot "..\src\KeeLiveSync\bin\Debug\net48\KeeLiveSync.dll"),
    [string]$KeePass = (Join-Path $env:USERPROFILE "KeeLiveSyncDEV"),
    [string]$Out = (Join-Path $PSScriptRoot "..\installer\keelivesync.ico")
)
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing, System.Windows.Forms
# Theme verweist auf KeePass-Typen; KeePass.exe muss vorher geladen sein
[Reflection.Assembly]::LoadFrom((Join-Path $KeePass "KeePass.exe")) | Out-Null
$asm = [Reflection.Assembly]::LoadFrom((Resolve-Path $Dll))
$logo = $asm.GetType("KeeLiveSync.UI.Theme").GetMethod("Logo", [Reflection.BindingFlags]"Static,NonPublic,Public")

$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$images = foreach ($s in $sizes) {
    $bmp = $logo.Invoke($null, @([int]$s))
    $ms = New-Object IO.MemoryStream
    $bmp.Save($ms, [Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    , $ms.ToArray()
}

$fs = [IO.File]::Create([IO.Path]::GetFullPath($Out))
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
"Symbol geschrieben: $Out ($($sizes -join ', ') px)"
