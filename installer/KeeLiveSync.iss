; KeeLiveSync – Setup für das KeePass-Plugin (Inno Setup 6)
; Baut die Release-Action: iscc /DAppVersion=1.2.3 /DSourceDir=..\release\KeeLiveSync installer\KeeLiveSync.iss
; Kopiert KeeLiveSync.dll in den Plugins-Ordner von KeePass (installiert oder portabel); eine vorhandene
; KeeLiveSync.dll unter Plugins\ wird an ihrem Ort ersetzt. Läuft KeePass aus diesem Ordner, bietet das Setup an, es
; zu schließen (Restart Manager: nur Prozesse mit dieser KeePass.exe oder dieser DLL, keine KeePass-Instanzen aus
; anderen Ordnern), und am Ende, KeePass wieder zu starten.
; Kein Deinstallationsprogramm, kein Eintrag unter "Apps"/"Programme und Features": entfernt wird das Plugin
; wie jedes KeePass-Plugin durch Löschen der DLL.
; Aufruf aus dem Plugin (Update): /SP- /KLSUPDATE /LANG=de|en /DIR="<KeePass-Ordner>" /CURRENTUSER|/ALLUSERS
;   /KLSUPDATE überspringt die Ordnerwahl; /CURRENTUSER ohne Windows-Abfrage (beschreibbarer Ordner).

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\release\KeeLiveSync"
#endif

[Setup]
AppId={{3B7C9E52-8F1D-4A6B-9C2E-5D4F7A1B0E63}
AppName=KeeLiveSync
AppVersion={#AppVersion}
AppVerName=KeeLiveSync {#AppVersion}
AppPublisher=KeeLiveSync
AppPublisherURL=https://github.com/KeeLiveSync/KeeLiveSync
AppSupportURL=https://github.com/KeeLiveSync/KeeLiveSync/issues
AppUpdatesURL=https://github.com/KeeLiveSync/KeeLiveSync/releases
; {app} ist der KeePass-Ordner (installiert oder portabel); die DLL landet in {code:PluginDir}
DefaultDirName={code:DefaultKeePassDir}
AppendDefaultDirName=no
DirExistsWarning=no
DisableProgramGroupPage=yes
Uninstallable=no
CreateUninstallRegKey=no
; Programme-Ordner braucht Administratorrechte; das Plugin gibt /CURRENTUSER mit, wenn der Ordner beschreibbar ist
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=commandline
; Seite „Anwendungen automatisch schließen“, wenn KeePass aus dem gewählten Ordner läuft (KeePass.exe zusätzlich
; in RegisterExtraCloseApplicationsResources, damit es auch bei der ersten Installation erkannt wird)
CloseApplications=yes
CloseApplicationsFilter=*.dll
; KeePass meldet sich nicht beim Restart Manager an; den Neustart übernimmt [Run]
RestartApplications=no
OutputDir=..\release
OutputBaseFilename=KeeLiveSync-Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
; Standardgröße wie klassische Setups (modern ist sonst größer)
WizardSizePercent=100
; Startseite im Stil der Abschlussseite (großes Logo links); „Installieren“ sitzt dort bzw. auf der Ordnerwahl,
; die Seite „Bereit zur Installation“ entfällt
DisableWelcomePage=no
DisableReadyPage=yes
; Logo des Plugins (erzeugt mit tools/make-setup-images.ps1); Inno wählt je Anzeigegröße das passende Bild
SetupIconFile=keelivesync.ico
WizardImageFile=wizard-202x386.png,wizard-336x643.png,wizard-430x824.png
WizardSmallImageFile=wizard-small-58.png,wizard-small-97.png,wizard-small-124.png
VersionInfoVersion={#AppVersion}
VersionInfoProductName=KeeLiveSync

[Languages]
Name: "de"; MessagesFile: "compiler:Languages\German.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[Messages]
de.WelcomeLabel1=KeeLiveSync {#AppVersion} installieren
de.WelcomeLabel2=Das Setup installiert KeeLiveSync {#AppVersion} als Plugin in KeePass.%n%nEin laufendes KeePass wird dafür kurz geschlossen. Am Ende kannst du KeePass wieder starten.
de.ClickNext=
de.WizardSelectDir=KeePass-Ordner auswählen
de.SelectDirDesc=In welchem Ordner ist KeePass installiert?
de.SelectDirLabel3=KeeLiveSync wird im Plugin-Ordner von KeePass installiert.
de.SelectDirBrowseLabel=Der Ordner deines KeePass ist bereits eingetragen. Verwendest du ein anderes, zum Beispiel eine portable Version, wähle über „Durchsuchen“ den Ordner mit KeePass.exe.
de.PreparingDesc=Das Setup bereitet die Installation von KeeLiveSync vor.
de.ApplicationsFound=KeePass ist geöffnet. Damit KeeLiveSync installiert werden kann, muss KeePass geschlossen werden.
de.ApplicationsFound2=KeePass ist geöffnet. Damit KeeLiveSync installiert werden kann, muss KeePass geschlossen werden.
de.CloseApplications=KeePass &automatisch schließen
de.DontCloseApplications=KeePass &nicht schließen
de.InstallingLabel=KeeLiveSync wird installiert …
de.FinishedHeadingLabel=KeeLiveSync ist installiert
de.FinishedLabelNoIcons=KeeLiveSync {#AppVersion} ist jetzt in KeePass installiert.
de.FinishedLabel=KeeLiveSync {#AppVersion} ist jetzt in KeePass installiert.
de.ClickFinish=Klicke auf „Fertigstellen“, um das Setup zu beenden.
en.WelcomeLabel1=Install KeeLiveSync {#AppVersion}
en.WelcomeLabel2=Setup installs KeeLiveSync {#AppVersion} as a plugin in KeePass.%n%nA running KeePass is closed briefly for this. At the end you can start KeePass again.
en.ClickNext=
en.WizardSelectDir=Select the KeePass folder
en.SelectDirDesc=Where is KeePass installed?
en.SelectDirLabel3=KeeLiveSync is installed into the plugin folder of KeePass.
en.SelectDirBrowseLabel=The folder of your KeePass is already filled in. If you use a different one, for example a portable version, click Browse and select the folder containing KeePass.exe.
en.PreparingDesc=Setup is preparing to install KeeLiveSync.
en.ApplicationsFound=KeePass is open. KeePass has to be closed so that KeeLiveSync can be installed.
en.ApplicationsFound2=KeePass is open. KeePass has to be closed so that KeeLiveSync can be installed.
en.CloseApplications=&Close KeePass automatically
en.DontCloseApplications=&Do not close KeePass
en.InstallingLabel=Installing KeeLiveSync …
en.FinishedHeadingLabel=KeeLiveSync is installed
en.FinishedLabelNoIcons=KeeLiveSync {#AppVersion} is now installed in KeePass.
en.FinishedLabel=KeeLiveSync {#AppVersion} is now installed in KeePass.
en.ClickFinish=Click Finish to exit Setup.

[CustomMessages]
de.TargetFolder=Zielordner:%n%1
en.TargetFolder=Target folder:%n%1
de.NoKeePassExe=In diesem Ordner gibt es keine KeePass.exe. Bitte wähle den KeePass-Ordner.
en.NoKeePassExe=There is no KeePass.exe in this folder. Please select the KeePass folder.
de.UpdateTitle=KeeLiveSync auf Version {#AppVersion} aktualisieren
en.UpdateTitle=Update KeeLiveSync to version {#AppVersion}
de.StartKeePass=KeePass starten
en.StartKeePass=Start KeePass

[Files]
Source: "{#SourceDir}\KeeLiveSync.dll"; DestDir: "{code:PluginDir}"; Flags: ignoreversion

[Run]
Filename: "{app}\KeePass.exe"; Description: "{cm:StartKeePass}"; Flags: postinstall nowait runasoriginaluser

[Code]
var
  FoundPluginDir: String;
  TargetLabel: TNewStaticText;

function IsUpdate: Boolean;
var
  I: Integer;
begin
  Result := False;
  for I := 1 to ParamCount do
    if CompareText(ParamStr(I), '/KLSUPDATE') = 0 then Result := True;
end;

// Ordner der ersten laufenden KeePass.exe (WMI), sonst leer
function RunningKeePassDir: String;
var
  Locator, Service, Processes, Process: Variant;
  I: Integer;
begin
  Result := '';
  try
    Locator := CreateOleObject('WbemScripting.SWbemLocator');
    Service := Locator.ConnectServer('.', 'root\CIMV2');
    Processes := Service.ExecQuery('SELECT ExecutablePath FROM Win32_Process WHERE Name = ''KeePass.exe''');
    for I := 0 to Processes.Count - 1 do
    begin
      Process := Processes.ItemIndex(I);
      if (Result = '') and not VarIsNull(Process.ExecutablePath) then Result := ExtractFileDir(Process.ExecutablePath);
    end;
  except
  end;
end;

// Vorschlag: laufendes KeePass (auch portabel), sonst die Installation von KeePass, sonst der Standardpfad
function DefaultKeePassDir(Param: String): String;
var
  Dir: String;
begin
  Result := RunningKeePassDir;
  if (Result <> '') and FileExists(AddBackslash(Result) + 'KeePass.exe') then Exit;
  Result := '';
  if RegQueryStringValue(HKLM, 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\KeePassPasswordSafe2_is1', 'InstallLocation', Dir) or
     RegQueryStringValue(HKLM, 'SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\KeePassPasswordSafe2_is1', 'InstallLocation', Dir) or
     RegQueryStringValue(HKCU, 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\KeePassPasswordSafe2_is1', 'InstallLocation', Dir) then
    Result := RemoveBackslashUnlessRoot(Dir);
  if (Result = '') or not FileExists(AddBackslash(Result) + 'KeePass.exe') then
  begin
    if FileExists(ExpandConstant('{commonpf32}\KeePass Password Safe 2\KeePass.exe')) then
      Result := ExpandConstant('{commonpf32}\KeePass Password Safe 2')
    else if FileExists(ExpandConstant('{commonpf}\KeePass Password Safe 2\KeePass.exe')) then
      Result := ExpandConstant('{commonpf}\KeePass Password Safe 2')
    else
      Result := ExpandConstant('{commonpf32}\KeePass Password Safe 2');
  end;
end;

// Vorhandene KeeLiveSync.dll in Dir oder bis zu zwei Ebenen darunter; Ordner oder leer
function FindPlugin(Dir: String; Depth: Integer): String;
var
  F: TFindRec;
begin
  Result := '';
  if FileExists(AddBackslash(Dir) + 'KeeLiveSync.dll') then
  begin
    Result := RemoveBackslash(Dir);
    Exit;
  end;
  if Depth <= 0 then Exit;
  if FindFirst(AddBackslash(Dir) + '*', F) then
  try
    repeat
      if (F.Attributes and FILE_ATTRIBUTE_DIRECTORY <> 0) and (F.Name <> '.') and (F.Name <> '..') then
        Result := FindPlugin(AddBackslash(Dir) + F.Name, Depth - 1);
    until (Result <> '') or not FindNext(F);
  finally
    FindClose(F);
  end;
end;

// Zielordner der DLL im KeePass-Ordner KeePassDir: dort, wo KeeLiveSync schon liegt, sonst direkt in Plugins
function PluginDirIn(KeePassDir: String): String;
begin
  Result := FindPlugin(AddBackslash(KeePassDir) + 'Plugins', 2);
  if Result = '' then Result := AddBackslash(KeePassDir) + 'Plugins';
end;

// Zielordner der DLL bei der Installation ({app} steht dann fest)
function PluginDir(Param: String): String;
begin
  if FoundPluginDir = '' then
  begin
    FoundPluginDir := PluginDirIn(ExpandConstant('{app}'));
    Log('Plugin-Ordner: ' + FoundPluginDir);
  end;
  Result := FoundPluginDir;
end;

// Unter dem Ordnerfeld steht, wohin die DLL genau kommt; folgt jeder Änderung des Felds
procedure UpdateTargetLabel(Sender: TObject);
begin
  TargetLabel.Caption := FmtMessage(CustomMessage('TargetFolder'), [PluginDirIn(WizardForm.DirEdit.Text)]);
end;

procedure InitializeWizard;
begin
  if IsUpdate then WizardForm.WelcomeLabel1.Caption := CustomMessage('UpdateTitle');
  TargetLabel := TNewStaticText.Create(WizardForm);
  TargetLabel.Parent := WizardForm.SelectDirPage;
  TargetLabel.Left := WizardForm.DirEdit.Left;
  TargetLabel.Top := WizardForm.DirEdit.Top + WizardForm.DirEdit.Height + ScaleY(8);
  TargetLabel.Width := WizardForm.DirBrowseButton.Left + WizardForm.DirBrowseButton.Width - WizardForm.DirEdit.Left;
  TargetLabel.AutoSize := False;
  TargetLabel.WordWrap := True;
  TargetLabel.Height := ScaleY(30);
  TargetLabel.Font.Color := clGrayText;
  WizardForm.DirEdit.OnChange := @UpdateTargetLabel;
  UpdateTargetLabel(nil);
end;

// Laufendes KeePass aus dem gewählten Ordner auch dann schließen, wenn es KeeLiveSync noch nicht geladen hat
procedure RegisterExtraCloseApplicationsResources;
begin
  RegisterExtraCloseApplicationsResource(False, ExpandConstant('{app}\KeePass.exe'));
end;

// Update aus dem Plugin: Ordner steht fest (/DIR), die Startseite mit „Installieren“ ist die Bestätigung
function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := IsUpdate and (PageID = wpSelectDir) and FileExists(AddBackslash(WizardDirValue) + 'KeePass.exe');
end;

// Beim Update folgt auf die Startseite direkt die Installation, sonst auf die Ordnerwahl
procedure CurPageChanged(CurPageID: Integer);
begin
  if IsUpdate and (CurPageID = wpWelcome) then
    WizardForm.NextButton.Caption := SetupMessage(msgButtonInstall);
  // Ohne Seite „Bereit zur Installation“ startet die Ordnerwahl die Installation
  if CurPageID = wpSelectDir then
    WizardForm.NextButton.Caption := SetupMessage(msgButtonInstall);
  // „Abbrechen“ ist auf der Abschlussseite ausgeblendet: „Fertigstellen“ an den rechten Rand
  if CurPageID = wpFinished then
    WizardForm.NextButton.Left := WizardForm.CancelButton.Left + WizardForm.CancelButton.Width - WizardForm.NextButton.Width;
end;

// Nur in einen Ordner mit KeePass.exe installieren
function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if (CurPageID = wpSelectDir) and not FileExists(AddBackslash(WizardDirValue) + 'KeePass.exe') then
  begin
    MsgBox(CustomMessage('NoKeePassExe'), mbError, MB_OK);
    Result := False;
  end;
end;
