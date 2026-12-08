# KeeLiveSync

[![CodeQL](https://github.com/KeeLiveSync/KeeLiveSync/actions/workflows/codeql.yml/badge.svg)](https://github.com/KeeLiveSync/KeeLiveSync/actions/workflows/codeql.yml)

**Live synchronization of KeePass 2 databases in Microsoft OneDrive – personal and Microsoft 365.**

KeeLiveSync is a plugin for [KeePass Password Safe 2](https://keepass.info)
([listed on keepass.info](https://keepass.info/plugins.html#keelivesync)). It opens a database stored in
OneDrive instantly from a local copy, keeps it in sync in the background and merges changes made by other
people or devices – while the database stays open, without reloading and without losing your place in the
entry list.

It is made for databases shared by several people – a household, a small team or a company – each with their
own PC and a phone app such as KeePassium. Personal Microsoft accounts and Microsoft 365 work accounts can
work on the same database.

> Eine deutsche Beschreibung mit deutschen Screenshots steht [weiter unten](#deutsch).

## Screenshots

| Open from OneDrive | Open a shared database |
| --- | --- |
| ![Open from OneDrive](docs/screenshots/en/open-onedrive.png) | ![Open a shared database](docs/screenshots/en/open-shared-link.png) |

| Personal account, organization's link | Options |
| --- | --- |
| ![Guest sign-in](docs/screenshots/en/open-guest.png) | ![Options](docs/screenshots/en/options.png) |

| Changes from others | Status bar and its menu | Update |
| --- | --- | --- |
| ![Notice](docs/screenshots/en/notification.png) | ![Status bar](docs/screenshots/en/status-bar.png)<br><br>![Menu](docs/screenshots/en/status-menu.png) | ![Update notice](docs/screenshots/en/update-notice.png)<br><br>![Setup](docs/screenshots/en/setup.png) |

<sub>Example data. Screenshots are generated with `tools/screenshots.ps1` and `tools/setup-screenshots.ps1`.</sub>

## Features

- **Opens instantly** from a local copy; the cloud is checked afterwards.
- **Live updates.** OneDrive reports changes via push (about 30 seconds); no periodic downloads.
- **Real merging** with KeePass' own synchronization – new, changed, moved and deleted entries.
- **No lost changes.** If two devices save at the same time, KeeLiveSync merges instead of overwriting.
  If a phone app overwrote the file, the lost changes are restored from the OneDrive version history.
- **Quiet.** Only the affected rows of the entry list change; scroll position and selection are kept.
  While you edit an entry, incoming changes wait until the dialog is closed.
- **Saves and uploads immediately** after you press OK (optional, on by default).
- **Know who changed what.** A notice lists the changed entries and the account that saved them;
  "Show" lists exactly these entries, "Recent changes" shows the last 20 syncs again.
- **Personal and Microsoft 365 accounts together.** Several accounts and databases at the same time. A personal
  Microsoft account (outlook.com, hotmail …) can open a database from an organization's OneDrive as an invited
  guest – KeeLiveSync offers the guest sign-in when such a link is pasted. No Microsoft 365 license is needed for
  the guest.
- **Sharing links** from OneDrive ("Share" → "Copy link"), also long links copied from the browser. Links that only
  allow viewing are rejected with a clear message, because KeeLiveSync has to upload changes.
- **Microsoft 365 sign-in for companies:** pick the account before signing in; if the organization has to approve
  the app, KeeLiveSync asks for the administrator approval once and then continues with the user's account.
- **Windows Hello for all linked databases.** One confirmation with face, fingerprint or PIN unlocks every
  database that KeeLiveSync unlocks this way – also after KeePass was locked. Linked databases you choose open
  together when KeePass starts, in the order you choose. Local databases are not affected.
- **Updates with one click.** A new version appears in the status indicator; the signed setup is downloaded,
  checked and installed. "What's new" is always one click away.
- **Status at a glance** in the KeePass status bar, with a menu (▾) for sync, recent changes, options and
  updates, and a reminder when the Microsoft sign-in has expired – until then you keep working with the local copy.
- **KeePass triggers and other plugins keep working**: the quiet save raises the same events as a
  normal save.
- **Seven languages**, following the KeePass language.

## Installation

Run `KeeLiveSync-Setup.exe` from the [latest release](https://github.com/KeeLiveSync/KeeLiveSync/releases/latest).
It finds KeePass (installed or portable), closes it if it uses KeeLiveSync and offers to start it again. The setup
adds no entry to the Windows list of apps; to remove KeeLiveSync, delete `KeeLiveSync.dll` from the `Plugins`
folder of KeePass.

Without the setup: copy `KeeLiveSync.dll` from the release into the `Plugins` folder of KeePass
(e.g. `C:\Program Files\KeePass Password Safe 2\Plugins`) and restart KeePass.

**Updates:** KeeLiveSync checks for new versions at startup and once a day (can be switched off in the
options). A new version appears in the status indicator at the bottom right; **Update to version …** downloads
the setup, checks its signature and starts it. After the update, a notice offers **What's new**; later you find it
in the menu of the status indicator and next to the version number in the options.

Requirements: KeePass 2.x on Windows (tested with 2.61.1 and 2.62), .NET Framework 4.8 and a Microsoft account
with OneDrive – personal or Microsoft 365 work account (an administrator may have to approve the app
once). Releases are signed, see [Verifying a download](docs/TECHNICAL.md#verifying-a-download).

## Usage

1. **File → Open → Open from the cloud (KeeLiveSync) …**
2. **Sign in with Microsoft**: choose one of the accounts used on this PC or enter an address (once per account).
3. Pick the database in **My OneDrive**, or paste a sharing link in the **Sharing link** tab.
4. Enter the master key as usual.

After that, open it again via KeePass' recent files list. Options are under
**Tools → KeeLiveSync → Options** or in the menu of the status indicator at the bottom right (▾), which also
offers **Open from the cloud …**.

**Phone apps** write directly to OneDrive. If an app asks what to do because the file has changed,
choose **Merge** where offered. If it overwrites anyway, KeeLiveSync restores the lost changes the next
time a PC with the plugin is online (up to 10 skipped versions).

## Sharing a database

Share the database or its folder with **"Can edit"** – without password and without "Block download".

| Database is in | Opened with | Works? | How to share |
| --- | --- | --- | --- |
| personal OneDrive | personal account | yes | "Can edit" link, or invite the address |
| organization's OneDrive (Microsoft 365) | account of the same organization | yes | any "Can edit" link the person may use |
| organization's OneDrive (Microsoft 365) | personal account | yes, **as a guest** | "Specific people" with the person's address |
| personal OneDrive | Microsoft 365 work account | no | Microsoft does not allow this |

- **Guest access:** sharing with "Specific people" invites the personal account as a guest of the organization.
  When the link is pasted, KeeLiveSync offers **Sign in as a guest at …**; the guest signs in with their normal
  Microsoft password. An existing guest account for that organization is used automatically.
- Links for "Anyone" or "People in the organization" do not make anybody a guest, and password-protected
  links cannot be opened by any app through Microsoft's interface.

**Personal and shared database together:** open both with KeeLiveSync, each in its own tab. Under
**Tools → KeeLiveSync → Options → Databases** you set for each linked database:

- **Unlock automatically** – on for new links. Checked databases are unlocked when KeePass starts, and after
  locking they are unlocked together as soon as you unlock one database. Databases without the checkmark remain available as
  locked tabs; click the tab to unlock one. The top checked database is always unlocked first
  and is in front at startup; the arrows next to the list change the order. Each person sets this on their own PC, so everyone sees their own passwords first.
- **Windows Hello** – after the first unlock with the master key, KeeLiveSync offers this once; a click on the box
  in the Windows Hello column turns it on or off. One confirmation is then enough for all databases that are
  unlocked together; KeePass asks for the master keys of the others afterwards. The tab that was active stays active.

The settings work with one linked database, with several, and next to local databases, which KeePass or other
plugins keep unlocking as before. If you used KeePassWinHello for a linked database, KeeLiveSync takes over its
key the next time the database is open, and KeePassWinHello no longer asks for it.

## Security and privacy

- KeeLiveSync talks only to Microsoft (sign-in and Microsoft Graph) and, for updates, to GitHub. No own server,
  no telemetry.
- The database leaves your PC only encrypted, exactly as KeePass saves it; the master key is never
  transmitted. The sign-in token is stored encrypted with Windows DPAPI.
- Updates are installed only if the checksums are signed with the KeeLiveSync release key and the version is newer.
- Logs never contain passwords, tokens or database contents.
- **Windows Hello:** the master keys are stored encrypted in the Windows Credential Manager of this PC. The key
  that encrypts them is protected by a device-bound Windows Hello key and is usable only after confirming with
  face, fingerprint or PIN; it is kept in memory only while a linked database is unlocked. A key file is stored
  only as its path and is still needed. Remove all keys under **Tools → KeeLiveSync → Options → Settings → Windows Hello**.
  The approach follows [KeePassWinHello](https://github.com/sirAndros/KeePassWinHello) (MIT license).

**Recommendation:** anyone who gets access to your Microsoft account or the shared folder can copy a cloud
database and attack it offline. Protect it with a **key file** (kept only locally on each device and
handed over separately, e.g. on a USB stick) or a **hardware key**, plus a long, unique master password
and two-factor sign-in for the Microsoft account.

## Limits

- KeeLiveSync cannot control phone apps. What they overwrite is restored from the version history – as
  long as OneDrive still keeps that version, at most 10 versions were skipped and a PC with KeeLiveSync
  is running.
- Phone apps may not support guest access: KeePassium, for example, cannot open a database from an
  organization's OneDrive with a personal account
  ([keepassium/KeePassium#562](https://github.com/keepassium/KeePassium/issues/562)).
- With "Save changes immediately" switched off, unsaved changes exist only in the open KeePass.
- KeeLiveSync does not replace a backup.

How it works in detail, what has been tested and how to build it: [technical details](docs/TECHNICAL.md).

## Translations

English and German are written in the code; all other languages are JSON files in
[`src/KeeLiveSync/Languages`](src/KeeLiveSync/Languages). French, Spanish, Italian, Dutch and Polish are
machine translations – **corrections are very welcome** as a pull request that changes only the JSON file.

- New language: create `<ISO 639-1 code>.json` (e.g. `pt.json`) with `{"_language": "Português"}`, run
  `python tools/i18n.py update` to add all texts, then translate.
- `{0}`, `{1}` … are placeholders and must stay. Polish uses an extra key `"<English plural>#few"` for
  2–4, 22–24 …
- `python tools/i18n.py check` reports missing texts and wrong placeholders.

## License

[GNU General Public License v3.0](LICENSE) © 2026 Michael Kaufmann

KeePass is © Dominik Reichl and licensed under the GPL. Microsoft and OneDrive are trademarks of the
Microsoft group of companies. KeeLiveSync is an independent project and not affiliated with or endorsed
by Microsoft or the KeePass project.

---

## Deutsch

KeeLiveSync ist ein Plugin für KeePass 2, das eine Datenbank in OneDrive live synchron hält – im privaten
OneDrive ebenso wie in Microsoft 365. Gedacht ist es für Datenbanken, die mehrere Personen gemeinsam nutzen –
im Haushalt, im kleinen Team oder in der Firma –, jede am eigenen PC und dazu am Handy, etwa mit KeePassium.
Private Microsoft-Konten und Microsoft-365-Konten können an derselben Datenbank arbeiten.

### Screenshots

| Aus OneDrive öffnen | Freigegebene Datenbank öffnen |
| --- | --- |
| ![Aus OneDrive öffnen](docs/screenshots/de/open-onedrive.png) | ![Freigegebene Datenbank öffnen](docs/screenshots/de/open-shared-link.png) |

| Privates Konto, Link einer Organisation | Optionen |
| --- | --- |
| ![Gast-Anmeldung](docs/screenshots/de/open-guest.png) | ![Optionen](docs/screenshots/de/options.png) |

| Änderungen anderer | Statusleiste und Menü | Update |
| --- | --- | --- |
| ![Einblendung](docs/screenshots/de/notification.png) | ![Statusleiste](docs/screenshots/de/status-bar.png)<br><br>![Menü](docs/screenshots/de/status-menu.png) | ![Update-Hinweis](docs/screenshots/de/update-notice.png)<br><br>![Setup](docs/screenshots/de/setup.png) |

<sub>Beispieldaten.</sub>

### Was es kann

- Die Datenbank öffnet sofort aus einer lokalen Kopie und lässt sich auch offline nutzen.
- Änderungen anderer erscheinen nach etwa 30 Sekunden in der offenen Liste – ohne Neuladen; Scrollposition
  und markierter Eintrag bleiben.
- Speichern zwei Geräte gleichzeitig, wird zusammengeführt statt überschrieben. Hat eine Handy-App die Datei
  überschrieben, holt KeeLiveSync die verlorenen Einträge aus dem OneDrive-Versionsverlauf zurück.
- Etwa eine Sekunde nach „OK“ ist eine Änderung gespeichert und hochgeladen (abschaltbar).
- Eine Einblendung zeigt, wer welche Einträge geändert hat.
- **Private und Microsoft-365-Konten gemeinsam:** mehrere Konten und Datenbanken gleichzeitig. Ein privates
  Microsoft-Konto (outlook.de, hotmail …) öffnet eine Datenbank aus dem OneDrive einer Organisation als
  eingeladener Gast – KeeLiveSync bietet die Gast-Anmeldung an, sobald so ein Link eingefügt wird. Der Gast
  braucht keine Microsoft-365-Lizenz.
- **Freigabelinks** aus OneDrive („Teilen“ → „Link kopieren“), auch lange Links aus der Adresszeile des
  Browsers. Links nur zum Anzeigen lehnt KeeLiveSync mit einer klaren Meldung ab, weil es Änderungen hochladen muss.
- **Microsoft-365-Anmeldung für Firmen:** Vor der Anmeldung wählst du das Konto. Muss die Organisation die App
  freigeben, fragt KeeLiveSync einmal die Zustimmung des Administrators ab und meldet danach das eigentliche
  Konto an.
- **Updates mit einem Klick:** Eine neue Version erscheint in der Statusanzeige; das signierte Setup wird
  geladen, geprüft und installiert. Die Neuerungen sind jederzeit einen Klick entfernt.
- **Windows Hello für alle verknüpften Datenbanken:** Eine Bestätigung mit Gesicht, Fingerabdruck oder PIN
  entsperrt alle Datenbanken, die KeeLiveSync so entsperrt – auch nach dem Sperren von KeePass. Ausgewählte
  verknüpfte Datenbanken öffnen zusammen beim Start von KeePass, in der gewählten Reihenfolge. Lokale Datenbanken bleiben
  unberührt.
- **Statusanzeige** unten rechts mit Menü (▾) für Abgleich, letzte Änderungen, Optionen und Updates.

### Installation

`KeeLiveSync-Setup.exe` aus dem [neuesten Release](https://github.com/KeeLiveSync/KeeLiveSync/releases/latest)
ausführen. Das Setup findet KeePass (installiert oder portabel), schließt es, wenn es KeeLiveSync verwendet, und
bietet am Ende an, KeePass wieder zu starten. Es legt keinen Eintrag in der Windows-Liste der Apps an; entfernt
wird KeeLiveSync durch Löschen von `KeeLiveSync.dll` im `Plugins`-Ordner von KeePass.

Ohne Setup: `KeeLiveSync.dll` aus dem Release in den `Plugins`-Ordner von KeePass kopieren und KeePass neu
starten.

**Updates:** KeeLiveSync sucht beim Start und einmal täglich nach neuen Versionen (in den Optionen abschaltbar).
Eine neue Version erscheint in der Statusanzeige unten rechts; **Auf Version … aktualisieren** lädt das Setup,
prüft die Signatur und startet es. Nach dem Update bietet eine Einblendung **Neuerungen** an; später findest du
sie im Menü der Statusanzeige und neben der Versionsnummer in den Optionen.

### Nutzung

1. **Datei → Öffnen → Aus der Cloud öffnen (KeeLiveSync) …**
2. **Mit Microsoft anmelden:** eines der auf diesem PC verwendeten Konten wählen oder eine Adresse eingeben
   (einmal je Konto).
3. Datenbank in **Mein OneDrive** wählen oder im Reiter **Freigabelink** einen Link einfügen.
4. Hauptschlüssel wie gewohnt eingeben.

Danach öffnest du sie wie gewohnt über „Zuletzt geöffnet“. Einstellungen: **Extras → KeeLiveSync →
Optionen** oder das Menü der Statusanzeige (▾).

Fragt eine Handy-App beim Speichern, ob überschrieben oder zusammengeführt werden soll, wähle
**„Zusammenführen“**.

**Eigene und gemeinsame Datenbank zusammen:** Öffne beide mit KeeLiveSync, jede in ihrem Tab. Unter
**Extras → KeeLiveSync → Optionen → Datenbanken** stellst du für jede verknüpfte Datenbank ein:

- **Automatisch entsperren** – bei neuen Verknüpfungen an. Angehakte Datenbanken werden beim Start von
  KeePass entsperrt und nach dem Sperren gemeinsam wieder, sobald du eine Datenbank entsperrst. Alle anderen bleiben
  als gesperrter Tab verfügbar und werden per Klick auf den Tab entsperrt. Die oberste angehakte wird immer
  zuerst entsperrt und ist beim Start im Vordergrund; die Pfeile neben der Liste ändern die Reihenfolge. Das stellt jede Person auf ihrem PC ein, so sieht jeder zuerst
  die eigenen Passwörter.
- **Windows Hello** – nach dem ersten Entsperren mit dem Hauptschlüssel bietet KeeLiveSync das einmal an; ein
  Klick auf das Kästchen in der Spalte „Windows Hello“ schaltet es ein oder aus. Eine Bestätigung genügt dann für
  alle Datenbanken, die gemeinsam entsperrt werden; die Hauptschlüssel der übrigen fragt KeePass danach ab. Der zuvor aktive
  Tab bleibt aktiv.

Das passt für eine verknüpfte Datenbank, für mehrere und neben lokalen Datenbanken; die entsperren KeePass oder
andere Plugins wie bisher. Hast du eine verknüpfte Datenbank bisher mit KeePassWinHello entsperrt, übernimmt
KeeLiveSync deren Schlüssel, sobald die Datenbank das nächste Mal offen ist; KeePassWinHello fragt dann für sie
nicht mehr.

### Datenbank freigeben

Datenbank oder Ordner mit **„Kann bearbeiten“** freigeben – ohne Kennwort und ohne Download-Sperre.

| Datenbank liegt in | Geöffnet mit | Geht das? | So freigeben |
| --- | --- | --- | --- |
| privatem OneDrive | privatem Konto | ja | Link „Kann bearbeiten“ oder Adresse einladen |
| OneDrive einer Organisation (Microsoft 365) | Konto derselben Organisation | ja | jeder Link „Kann bearbeiten“, den die Person nutzen darf |
| OneDrive einer Organisation (Microsoft 365) | privatem Konto | ja, **als Gast** | „Bestimmte Personen“ mit der Adresse der Person |
| privatem OneDrive | Microsoft-365-Konto | nein | lässt Microsoft nicht zu |

- **Gastzugang:** Die Freigabe an „Bestimmte Personen“ lädt das private Konto als Gast der Organisation ein.
  Beim Einfügen des Links bietet KeeLiveSync **Als Gast bei … anmelden** an; angemeldet wird mit dem normalen
  Kennwort des Microsoft-Kontos. Ein vorhandenes Gastkonto bei dieser Organisation nimmt KeeLiveSync automatisch.
- Links für „Jeder“ oder „Personen in der Organisation“ machen niemanden zum Gast, und kennwortgeschützte Links
  kann über Microsofts Schnittstelle keine App öffnen.
- Handy-Apps können das teils nicht: KeePassium etwa öffnet mit einem privaten Konto keine Datenbank aus dem
  OneDrive einer Organisation ([keepassium/KeePassium#562](https://github.com/keepassium/KeePassium/issues/562)).

### Sicherheit

KeeLiveSync spricht nur mit Microsoft und für Updates mit GitHub, ohne eigenen Server und ohne Telemetrie; die
Datenbank verlässt den PC nur verschlüsselt. Updates werden nur installiert, wenn die Prüfsummen mit dem
KeeLiveSync-Release-Schlüssel signiert sind und die Version neuer ist. Schütze eine Cloud-Datenbank zusätzlich mit
einer **Schlüsseldatei**, die nur lokal auf den Geräten liegt, oder einem **Hardware-Schlüssel**. KeeLiveSync
ersetzt kein Backup.

**Windows Hello:** Die Hauptschlüssel liegen verschlüsselt in der Windows-Anmeldeinformationsverwaltung dieses PCs.
Der Schlüssel dazu ist mit einem gerätegebundenen Windows-Hello-Schlüssel geschützt und erst nach Bestätigung mit
Gesicht, Fingerabdruck oder PIN nutzbar; im Speicher bleibt er nur, solange eine verknüpfte Datenbank entsperrt
ist. Eine Schlüsseldatei wird nur als Pfad gespeichert und bleibt nötig. Alle Schlüssel löschst du unter
**Extras → KeeLiveSync → Optionen → Einstellungen → Windows Hello**. Vorbild ist
[KeePassWinHello](https://github.com/sirAndros/KeePassWinHello) (MIT-Lizenz).
