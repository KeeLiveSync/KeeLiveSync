<#
Erzeugt Screenshots der Startseite des Setups (Update) auf Englisch und Deutsch.
Das Setup läuft gegen einen leeren Testordner mit einer Platzhalter-KeePass.exe und wird nach dem Bild beendet,
es installiert nichts.
Aufruf: powershell -File tools\setup-screenshots.ps1 -Setup release\KeeLiveSync-Setup-1.2.3.exe [-Out docs\screenshots]
#>
param(
    [Parameter(Mandatory = $true)][string]$Setup,
    [string]$Out
)
$ErrorActionPreference = "Stop"
if (-not $Out) { $Out = Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) "..\docs\screenshots" }
Add-Type -AssemblyName System.Drawing
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class SetupShot {
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out R r);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    public struct R { public int L, T, Rt, B; }
}
"@
[void][SetupShot]::SetProcessDPIAware()
$dir = Join-Path ([IO.Path]::GetTempPath()) ("kls-setup-shot-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force (Join-Path $dir "Plugins") | Out-Null
Set-Content (Join-Path $dir "KeePass.exe") "Platzhalter"
try {
    foreach ($lang in "en", "de") {
        Start-Process (Resolve-Path $Setup) -ArgumentList "/SP- /KLSUPDATE /LANG=$lang /CURRENTUSER `"/DIR=$dir`""
        $win = $null
        for ($i = 0; $i -lt 40 -and -not $win; $i++) {
            Start-Sleep -Milliseconds 250
            $win = Get-Process | Where-Object { $_.MainWindowTitle -like "Setup - KeeLiveSync*" } | Select-Object -First 1
        }
        if (-not $win) { throw "Setup-Fenster nicht gefunden" }
        Start-Sleep -Milliseconds 800
        $r = New-Object SetupShot+R
        [void][SetupShot]::GetWindowRect($win.MainWindowHandle, [ref]$r)
        $bmp = New-Object Drawing.Bitmap ($r.Rt - $r.L), ($r.B - $r.T)
        $g = [Drawing.Graphics]::FromImage($bmp); $dc = $g.GetHdc()
        [void][SetupShot]::PrintWindow($win.MainWindowHandle, $dc, 2)
        $g.ReleaseHdc($dc); $g.Dispose()
        $target = Join-Path $Out $lang
        New-Item -ItemType Directory -Force $target | Out-Null
        $file = Join-Path $target "setup.png"
        $bmp.Save($file, [Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
        "gespeichert: $file"
        Get-Process | Where-Object { $_.ProcessName -like "KeeLiveSync-Setup*" } | Stop-Process -Force
        Start-Sleep -Milliseconds 500
    }
}
finally {
    Remove-Item -Recurse -Force $dir -ErrorAction SilentlyContinue
}
