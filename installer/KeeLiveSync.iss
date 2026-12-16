; KeeLiveSync – Setup für das KeePass-Plugin (Inno Setup 6)
; Baut die Release-Action: iscc /DAppVersion=1.2.3 /DSourceDir=..\release\KeeLiveSync installer\KeeLiveSync.iss
; Kopiert KeeLiveSync.dll in den Plugins-Ordner von KeePass (installiert oder portabel); eine vorhandene
; KeeLiveSync.dll unter Plugins\ wird an ihrem Ort ersetzt. Läuft KeePass aus diesem Ordner, bietet das Setup an, es
; zu schließen (nur KeePass mit dieser KeePass.exe in dieser Windows-Sitzung, keine KeePass-Instanzen aus anderen
; Ordnern), und am Ende, KeePass wieder zu starten, wenn das Setup es beendet hat.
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
; KeePass schließt die eigene Seite „KeePass schließen“ (ClosePage); die Anwendungserkennung des Setups schließt
; nichts, sobald ein KeePass in einer anderen Windows-Sitzung läuft. Den Neustart übernimmt [Run].
CloseApplications=no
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
; Windows-Sprache, sonst die erste: Englisch
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "de"; MessagesFile: "compiler:Languages\German.isl"

[Messages]
de.WelcomeLabel1=KeeLiveSync {#AppVersion} installieren
de.WelcomeLabel2=Das Setup installiert KeeLiveSync {#AppVersion} als Plugin in KeePass.%n%nEin laufendes KeePass wird dafür kurz geschlossen. Am Ende kannst du KeePass wieder starten.
de.ClickNext=
de.WizardSelectDir=KeePass-Ordner auswählen
de.SelectDirDesc=In welchem Ordner ist KeePass installiert?
de.SelectDirLabel3=KeeLiveSync wird im Plugin-Ordner von KeePass installiert.
de.SelectDirBrowseLabel=Der Ordner deines KeePass ist bereits eingetragen. Verwendest du ein anderes, zum Beispiel eine portable Version, wähle über „Durchsuchen“ den Ordner mit KeePass.exe.
de.PreparingDesc=Das Setup bereitet die Installation von KeeLiveSync vor.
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
de.KeePassOpen=KeePass ist geöffnet. Damit KeePass die neue Version von KeeLiveSync lädt, muss es geschlossen werden (wie Datei → Beenden). Am Ende kannst du KeePass wieder starten.
en.KeePassOpen=KeePass is open. It has to be closed so that it loads the new version of KeeLiveSync (like File → Exit). At the end you can start KeePass again.
de.KeePassClose=KeePass automatisch schließen
en.KeePassClose=Close KeePass automatically
de.KeePassKeep=KeePass nicht schließen (die neue Version gilt ab dem nächsten Start von KeePass)
en.KeePassKeep=Do not close KeePass (the new version applies from the next start of KeePass)
de.KeePassStillOpen=KeePass ließ sich nicht schließen. Bitte beende KeePass (Datei → Beenden) und klicke auf „Zurück“ und erneut auf „Installieren“.
en.KeePassStillOpen=KeePass could not be closed. Please exit KeePass (File → Exit), then click Back and Install again.
de.StartKeePass=KeePass starten
en.StartKeePass=Start KeePass

[Files]
Source: "{#SourceDir}\KeeLiveSync.dll"; DestDir: "{code:PluginDir}"; Flags: ignoreversion

[Run]
Filename: "{app}\KeePass.exe"; Description: "{cm:StartKeePass}"; Flags: postinstall nowait runasoriginaluser; Check: KeePassWasRunning

[Code]
var
  FoundPluginDir: String;
  TargetLabel: TNewStaticText;
  ClosePage: TInputOptionWizardPage;
  KeePassClosed: Boolean;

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

// Sitzung des Setups, für den Vergleich mit laufenden KeePass-Prozessen
function GetCurrentProcessId: Cardinal; external 'GetCurrentProcessId@kernel32.dll stdcall';
function ProcessIdToSessionId(ProcessId: Cardinal; var SessionId: Cardinal): Boolean; external 'ProcessIdToSessionId@kernel32.dll stdcall';

// Läuft dieses KeePass (Exe) in dieser Windows-Sitzung?
function KeePassRunningHere(Exe: String): Boolean;
var
  Session: Cardinal;
  Locator, Service, Found: Variant;
  I: Integer;
begin
  Result := False;
  if not ProcessIdToSessionId(GetCurrentProcessId, Session) then Exit;
  try
    Locator := CreateOleObject('WbemScripting.SWbemLocator');
    Service := Locator.ConnectServer('.', 'root\CIMV2');
    Found := Service.ExecQuery('SELECT SessionId, ExecutablePath FROM Win32_Process WHERE Name = ''KeePass.exe''');
    for I := 0 to Found.Count - 1 do
      if (Found.ItemIndex(I).SessionId = Session) and not VarIsNull(Found.ItemIndex(I).ExecutablePath) then
        if CompareText(Found.ItemIndex(I).ExecutablePath, Exe) = 0 then Result := True;
  except
    Log('Prozessliste nicht lesbar: ' + GetExceptionMessage);
  end;
end;

// Läuft das KeePass des gewählten Ordners in dieser Windows-Sitzung?
function KeePassOpen: Boolean;
begin
  Result := KeePassRunningHere(AddBackslash(WizardDirValue) + 'KeePass.exe');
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
  // Seite „KeePass schließen“ wie bei der Anwendungserkennung des Setups; nur wenn KeePass offen ist
  ClosePage := CreateInputOptionPage(wpSelectDir, SetupMessage(msgWizardPreparing), SetupMessage(msgPreparingDesc),
    CustomMessage('KeePassOpen'), True, False);
  ClosePage.Add(CustomMessage('KeePassClose'));
  ClosePage.Add(CustomMessage('KeePassKeep'));
  ClosePage.SelectedValueIndex := 0;
end;

function RegisterWindowMessage(Name: String): Cardinal; external 'RegisterWindowMessageW@user32.dll stdcall';
function GetDesktopWindow: HWND; external 'GetDesktopWindow@user32.dll stdcall';
function GetWindow(Wnd: HWND; Cmd: Cardinal): HWND; external 'GetWindow@user32.dll stdcall';
function GetWindowThreadProcessId(Wnd: HWND; var ProcessId: Cardinal): Cardinal; external 'GetWindowThreadProcessId@user32.dll stdcall';
function PostMessageW(Wnd: HWND; Msg: Cardinal; WParam, LParam: Longint): Boolean; external 'PostMessageW@user32.dll stdcall';

// Wie KeePass.exe -exit-all (registrierte Fensternachricht, wParam AppMessage.Exit = 2 → Datei → Beenden), aber nur an
// die Fenster der KeePass-Prozesse mit genau diesem Pfad in dieser Sitzung. -exit-all sendet an alle Fenster und
// beendet jedes KeePass der Sitzung, auch ein portables aus einem anderen Ordner. Gleicher Ablauf wie im KeePassFerry-Setup.
function SendKeePassExit(Exe: String): Integer;
var
  Session, Pid: Cardinal;
  Locator, Service, Found: Variant;
  Pids: TArrayOfString;
  Msg: Cardinal;
  Wnd: HWND;
  I: Integer;
begin
  Result := 0;
  if not ProcessIdToSessionId(GetCurrentProcessId, Session) then Exit;
  try
    Locator := CreateOleObject('WbemScripting.SWbemLocator');
    Service := Locator.ConnectServer('.', 'root\CIMV2');
    Found := Service.ExecQuery('SELECT ProcessId, SessionId, ExecutablePath FROM Win32_Process WHERE Name = ''KeePass.exe''');
    for I := 0 to Found.Count - 1 do
      if (Found.ItemIndex(I).SessionId = Session) and not VarIsNull(Found.ItemIndex(I).ExecutablePath) then
        if CompareText(Found.ItemIndex(I).ExecutablePath, Exe) = 0 then
        begin
          SetArrayLength(Pids, GetArrayLength(Pids) + 1);
          Pids[GetArrayLength(Pids) - 1] := IntToStr(Found.ItemIndex(I).ProcessId);
        end;
  except
    Log('Prozessliste nicht lesbar: ' + GetExceptionMessage);
    Exit;
  end;
  Msg := RegisterWindowMessage('EB2FE38E1A6A4A138CF561442F1CF25A');
  Wnd := GetWindow(GetDesktopWindow, 5); // GW_CHILD: erstes Fenster oberster Ebene
  while Wnd <> 0 do
  begin
    Pid := 0;
    GetWindowThreadProcessId(Wnd, Pid);
    for I := 0 to GetArrayLength(Pids) - 1 do
      if (IntToStr(Pid) = Pids[I]) and PostMessageW(Wnd, Msg, 2, 0) then Result := Result + 1;
    Wnd := GetWindow(Wnd, 2); // GW_HWNDNEXT
  end;
  Log('Beenden-Nachricht an ' + IntToStr(Result) + ' Fenster von ' + IntToStr(GetArrayLength(Pids)) + ' KeePass-Prozess(en) gesendet');
end;

// KeePass dieser Sitzung selbst beenden (wie Datei → Beenden, KeePass fragt bei ungespeicherten Änderungen). Die
// Anwendungserkennung des Setups schließt nichts, sobald ein KeePass in einer anderen Windows-Sitzung läuft.
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Exe: String;
  Waited: Integer;
begin
  Result := '';
  Exe := ExpandConstant('{app}\KeePass.exe');
  if not FileExists(Exe) or not KeePassRunningHere(Exe) then Exit;
  if ClosePage.SelectedValueIndex = 1 then
  begin
    Log('KeePass läuft, bleibt auf Wunsch offen');
    Exit;
  end;
  Log('KeePass läuft, wird beendet');
  SendKeePassExit(Exe);
  Waited := 0;
  while KeePassRunningHere(Exe) and (Waited < 30000) do
  begin
    Sleep(500);
    Waited := Waited + 500;
  end;
  if KeePassRunningHere(Exe) then Result := CustomMessage('KeePassStillOpen')
  else
  begin
    Log('KeePass beendet');
    KeePassClosed := True;
  end;
end;

// „KeePass starten“ am Ende nur, wenn das Setup KeePass selbst beendet hat
function KeePassWasRunning: Boolean;
begin
  Result := KeePassClosed;
end;

// Plugin-Datei, die ein KeePass in einer anderen Windows-Sitzung noch geladen hat (das Setup kann es dort nicht
// schließen): umbenennen statt ersetzen. Das laufende KeePass arbeitet mit der alten Datei weiter und lädt beim
// nächsten Start die neue; KeePass lädt nur *.dll, nicht *.old. Reste früherer Ersetzungen werden hier gelöscht.
procedure CurStepChanged(CurStep: TSetupStep);
var
  Dir, Dll, Old: String;
  FindRec: TFindRec;
begin
  if CurStep <> ssInstall then Exit;
  Dir := AddBackslash(PluginDir(''));
  Dll := Dir + 'KeeLiveSync.dll';
  if FindFirst(Dll + '.*.old', FindRec) then
  try
    repeat
      if DeleteFile(Dir + FindRec.Name) then Log('Alte Plugin-Datei gelöscht: ' + FindRec.Name);
    until not FindNext(FindRec);
  finally
    FindClose(FindRec);
  end;
  if FileExists(Dll) and not DeleteFile(Dll) then
  begin
    Old := Dll + '.' + GetDateTimeString('yyyymmddhhnnss', #0, #0) + '.old';
    if RenameFile(Dll, Old) then Log('Plugin-Datei in Gebrauch, umbenannt in ' + Old)
    else Log('Plugin-Datei in Gebrauch, Umbenennen fehlgeschlagen: ' + Dll);
  end;
end;

// Update aus dem Plugin: Ordner steht fest (/DIR), die Startseite mit „Installieren“ ist die Bestätigung
function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := IsUpdate and (PageID = wpSelectDir) and FileExists(AddBackslash(WizardDirValue) + 'KeePass.exe');
  if PageID = ClosePage.ID then Result := not KeePassOpen;
end;

// Beim Update folgt auf die Startseite direkt die Installation, sonst auf die Ordnerwahl
procedure CurPageChanged(CurPageID: Integer);
begin
  if IsUpdate and (CurPageID = wpWelcome) and not KeePassOpen then
    WizardForm.NextButton.Caption := SetupMessage(msgButtonInstall);
  // Ohne Seite „Bereit zur Installation“ startet die Ordnerwahl oder die Seite „KeePass schließen“ die Installation
  if (CurPageID = wpSelectDir) and not KeePassOpen then
    WizardForm.NextButton.Caption := SetupMessage(msgButtonInstall);
  if CurPageID = ClosePage.ID then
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
