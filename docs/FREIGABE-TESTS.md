# Freigabelinks aus Microsoft 365 – Testergebnisse

Stand: 4. Dezember 2026. Getestet mit dem Testwerkzeug `poc/SyncPoc` direkt gegen Microsoft Graph,
noch nicht in KeeLiveSync selbst. Alle Links zeigten auf Ordner im persönlichen OneDrive eines
Organisationskontos (`<firma>-my.sharepoint.com/.../personal/...`).

Beteiligte Konten:

- **Mitglied** – Konto der Organisation selbst (Besitzer der Ordner)
- **Privat A** – privates Microsoft-Konto (outlook.de), von der Organisation per Freigabe eingeladen
- **Privat B** – privates Microsoft-Konto (outlook.de), nie von der Organisation eingeladen

## Kernaussagen

1. **Graph kennt keinen anonymen Zugriff auf Firmen-OneDrives.** Ohne Anmeldung antwortet Graph mit
   401 (`Access token is empty`), auch bei „Jeder“-Links. Im Browser öffnet derselbe Link ohne Anmeldung.
   Microsoft dokumentiert das: Die Shares-API „always requires authentication and can't be used to access
   anonymously shared content without a user context“.
2. **Ein privates Konto mit der normalen Anmeldung (`/common`) kommt nie an Firmen-Links.** Graph
   antwortet mit **308** ohne Weiterleitungsziel – bei jedem Linktyp, auch mit
   `Prefer: redeemSharingLink`.
3. **Als Gast geht es.** Das private Konto meldet sich beim Mandanten der Organisation an
   (`login.microsoftonline.com/<mandant>/oauth2/v2.0/`). Kennwort und Anmeldeseite sind die des
   privaten Kontos; ein eigenes Gastkennwort gibt es nicht. Graph sieht das Konto dann als
   `<adresse>#EXT#@<firma>.onmicrosoft.com`. Eine Administratorzustimmung war in der getesteten
   Organisation nicht nötig.
4. **Gast wird man nur durch eine Freigabe an die eigene Adresse.** Ein nie eingeladenes Konto (Privat B)
   scheitert schon bei der Anmeldung: **AADSTS50020** – „User account … does not exist in tenant …
   The account needs to be added as an external user in the tenant first.“ Ein „Jeder“-Link legt keinen
   Gast an. Damit nützt ein „Jeder“-Link einem fremden privaten Konto in KeeLiveSync nichts.
5. **Gäste bleiben Gäste.** Das Löschen aller Freigaben entfernt den Zugriff auf den Ordner, aber nicht
   das Gastkonto im Verzeichnis der Organisation.

## Ergebnisse je Link

| Link-Einstellung | Privat (`/common`) | Gast (Privat A) | Mitglied |
|---|---|---|---|
| Jeder, kann bearbeiten | 308 | 403 ohne, **200 mit** `Prefer: redeemSharingLinkIfNecessary` | 200 |
| Jeder, kann anzeigen | 308 | 200, `roles: read` | 200 |
| Jeder mit Kennwort | 308 | 403 `sharingPasswordRequired` | 403 `sharingPasswordRequired` |
| Ausgewählte Personen (Adresse eingetragen) | 308 | 200 – mit und ohne `email=` im Link | 200 |
| Personen in der Organisation | – | **403** `accessDenied` | 200 |
| Download nicht möglich | – | – | 200, `type: blocksDownload`, `preventsDownload: true` |
| Nur Personen mit vorhandenem Zugriff (`/:f:/r/…`) | – | 200 nur mit bestehendem Zugriff, sonst 403 | 200 |
| Beliebiger Link, Konto nie eingeladen (Privat B) | – | Anmeldung scheitert: AADSTS50020 | – |

Hinweise:

- `Prefer: redeemSharingLink` (ohne „IfNecessary“) gibt dem Gast **dauerhaften** Zugriff, der auch über
  andere Links desselben Ordners wirkt. Für Tests deshalb nur `redeemSharingLinkIfNecessary` verwenden,
  sonst sind spätere Ergebnisse verfälscht.
- Auch private „Jeder“-Links brauchen den Header: Ein privates Konto, das den Link noch nie geöffnet hat,
  bekommt ohne `Prefer: redeemSharingLinkIfNecessary` 403, mit Header 200; danach klappen Abfrage und
  Download über Laufwerk und Element-ID auch ohne Header. KeeLiveSync schickt den Header seit 0.4.2 bei allen
  `/shares`-Abfragen.
- Ob ein Link eine E-Mail-Adresse (`email=`) enthält, sagt nichts über die Link-Art. Bei mehreren
  Empfängern fehlt sie. KeeLiveSync muss die Link-Art nicht kennen.
- Die Organisation lässt sich aus dem Link ableiten: `<firma>-my.sharepoint.com` →
  `<firma>.onmicrosoft.com`; die Mandanten-ID liefert
  `https://login.microsoftonline.com/<firma>.onmicrosoft.com/v2.0/.well-known/openid-configuration`.
- Auch direkte Ordneradressen (`/:f:/r/personal/…/Documents/<ordner>?d=…`) lassen sich über
  `/shares` auflösen.

## Rechte am Link

`GET /shares/{id}/permission` (mit `Prefer: redeemSharingLinkIfNecessary`) liefert die Einstellung des Links:

| Auswahl in OneDrive | Graph |
|---|---|
| Kann bearbeiten | `roles: ["write"]`, `type: "edit"` |
| Kann anzeigen | `roles: ["read"]`, `type: "view"` |
| Download nicht möglich | `roles: ["read"]`, `type: "blocksDownload"`, `preventsDownload: true` |
| Empfängerkreis | `scope`: `anonymous`, `users`, `organization`, `existingAccess` |
| Kennwort | `hasPassword` (nur für den Besitzer sichtbar; alle anderen bekommen 403) |

„Download nicht möglich“ bot im Test nur das private OneDrive an, der Freigabedialog der Organisation nur
„Kann bearbeiten“ und „Kann anzeigen“.

Achtung: Die Rolle beschreibt den **Link**, nicht die eigenen Rechte. Der Besitzer bekommt über einen
Nur-Lesen-Link ebenfalls `read`. Ob Schreiben wirklich geht, zeigt
verlässlich erst das Hochladen.

## Kennwortgeschützte Links

Nicht unterstützt. Graph bietet beim Öffnen eines Links keine Möglichkeit, ein Kennwort mitzugeben
(Kennwörter gibt es nur beim Erstellen über `createLink`). Recherche in Microsoft Q&A und im
rclone-Forum: niemand hat einen Weg gefunden. Das Nachbauen der Kennwortseite im Browser wäre keine
offizielle Schnittstelle und wird nicht verfolgt.

## „Jeder“-Links ohne Konto in der Organisation

Nicht möglich. Bekanntes, seit Jahren offenes Thema (Microsoft Q&A: Lesen und Hochladen in einem
öffentlich geteilten OneDrive-Ordner über Graph – ungelöst, Empfehlung nur „mit Anmeldung arbeiten“).
Inoffizielle Download-URLs (`download=1`) erlauben höchstens Lesen und sind nicht dokumentiert.

## Folgerungen für KeeLiveSync

| Situation | Graph-Antwort | Verhalten |
|---|---|---|
| Privates Konto, `*.sharepoint.com`-Link | 308 | Hinweis „gehört einer Organisation“ + „Als Gast anmelden“ anbieten |
| Gast-Anmeldung, Konto nicht eingeladen | AADSTS50020 | „Bitte den Ordner für ‚<adresse>‘ freigeben lassen (ausgewählte Personen, kann bearbeiten)“ |
| Link öffnen als Gast | – | immer mit `Prefer: redeemSharingLinkIfNecessary` |
| Kennwort am Link | 403 `sharingPasswordRequired` | „Kennwortgeschützte Links werden nicht unterstützt“ |
| `preventsDownload: true` | 200 | „Dieser Link verhindert das Herunterladen“ |
| `roles` ohne `write` | 200 | Fehler „Link erlaubt nur Lesen“ – ohne Schreibrecht kann KeeLiveSync nicht hochladen |
| sonstiges 403 | 403 `accessDenied` | „Dieser Link ist nicht für ‚<adresse>‘ freigegeben“ |

Empfehlung für Nutzer: Für Personen mit privatem Microsoft-Konto immer **„Von Ihnen ausgewählte
Personen“** mit deren Adresse und **„Kann bearbeiten“**, ohne Kennwort und ohne Download-Sperre.

## Gegenrichtung: privates OneDrive an ein Firmenkonto

Ordner im privaten OneDrive, freigegeben für die Adresse eines Firmenkontos („Kann bearbeiten“,
Link `https://1drv.ms/f/c/...?email=...`):

| Konto | Ergebnis |
|---|---|
| Firmenkonto (Empfänger) | 403 `accessDenied` – „The sharing link no longer exists, or you do not have permission to access it.“ (mit und ohne `email=`) |
| anderes privates Konto (Gegenprobe) | 403 `accessDenied` – „Access denied“ |

Die Antwort an das Firmenkonto ist die SharePoint-Meldung: Graph sucht den Link mit einem Firmen-Token
in der Firmenwelt und findet ihn dort nicht. Ein Firmenkonto kommt über Graph nicht an Freigaben aus
einem privaten OneDrive. Ein „Gast“-Weg wie in der anderen Richtung existiert nicht, private OneDrives
haben keinen Mandanten, bei dem man sich anmelden könnte.

„Jeder“-Link aus dem privaten OneDrive: Firmenkonto 403 (gleiche SharePoint-Meldung), beliebiges
anderes privates Konto 200, ohne Anmeldung 401. Im Browser öffnet derselbe Link ohne jede Anmeldung
(vorher abgemeldet geprüft). Ein Firmenkonto braucht also in jedem Fall zusätzlich
ein privates Microsoft-Konto.

## Andere Apps: KeePassium (iOS)

Nicht getestet, nur aus dem Quellcode abgeleitet (GitHub `keepassium/KeePassium`, Stand der Code-Suche
Dezember 2026): Anmeldung und Token-Abruf sind fest auf `login.microsoftonline.com/common/...` gesetzt
(`BasicOneDriveAuthProvider.swift`, `OneDriveAPI.swift`); eine Mandanten-Auswahl gibt es nicht.
Ein privates Konto landet damit wie oben immer im eigenen Mandanten – Freigaben aus einer Organisation
dürften in KeePassium nicht erreichbar sein. Mit einem Konto der Organisation selbst geht es
(„Shared with me“ wird unterstützt; laut KeePassium braucht OneDrive for Business die Premium-Version
und ggf. die Zustimmung der IT).

## Schreiben und Push als Gast

Getestet über einen „Jeder, kann bearbeiten“-Link, den der Gast eingelöst hatte, mit eigener Testdatei:

| Schritt | Ergebnis |
|---|---|
| Neue Datei hochladen | 201 |
| Hochladen mit aktuellem cTag (If-Match) | 200 |
| Hochladen mit veraltetem cTag | 412 – Schutz vor gleichzeitigen Änderungen greift |
| Herunterladen | 200, Inhalt korrekt |
| Push-Abo (`/drives/{id}/root/subscriptions/socketIo`) | 200, socket.io verbunden |
| Änderung durch den Gast selbst | Benachrichtigung nach ca. 30 s |
| Änderung durch das Mitglied (Besitzer) | Benachrichtigung beim Gast nach ca. 30 s |
| Löschen durch den Gast | 403 `accessDenied` (Löschen war über diesen Link nicht erlaubt; für KeeLiveSync unerheblich) |

## Gastkonto entfernt und neu eingeladen

Getestet in KeeLiveSync (0.5.0 in Arbeit), Gast „Privat A“ im Verzeichnis der Organisation gelöscht:

| Schritt | Ergebnis |
|---|---|
| `GET /me/drive` als Gast | 401 (auch vor dem Löschen) – Gäste haben kein eigenes OneDrive, `/me` klappt mit demselben Token |
| Token erneuern nach dem Löschen | 400 `invalid_grant`, AADSTS50020 („does not exist in tenant“) – sofort |
| Neue Anmeldung als Gast | Microsoft zeigt AADSTS50020 in der Kontoauswahl und bietet andere Konten an; keine Rückmeldung an die App |
| Neue Freigabe („Bestimmte Personen“) an dieselbe Adresse, dann Anmeldung | klappt; der Gast hat eine **neue Objekt-ID** |
| `GET /organization?$select=displayName` als Gast | Anzeigename der Organisation |

Folgerung: Verknüpfungen eines Gastkontos müssen nach einer neuen Einladung auf die neue ID umziehen. Ob ein nur
gesperrter Gast einen anderen Code bekommt (vermutlich AADSTS50057), ist nicht getestet.

## Noch offen

- Links direkt auf eine Datei (`:u:`, `:x:`) statt auf einen Ordner
- Links aus SharePoint-Seiten und Teams (`/:f:/s/…`)
- Organisationen, die Gästen die Zustimmung zu Apps verbieten oder Gäste ganz sperren
- Wie lange der Zugriff nach `redeemSharingLinkIfNecessary` hält (Microsoft nennt ihn vorübergehend); danach
  wäre `redeemSharingLink` (dauerhaft) für die Nutzung nötig

## Quellen

- [Microsoft Graph: shares-get](https://learn.microsoft.com/en-us/graph/api/shares-get?view=graph-rest-1.0)
- [Microsoft Graph: driveItem createLink](https://learn.microsoft.com/en-us/graph/api/driveitem-createlink)
- [Microsoft Graph: permission](https://learn.microsoft.com/en-us/graph/api/resources/permission)
- [Entra: Anwendungen und Benutzer authentifizieren (Gäste über Mandanten-Endpunkt)](https://learn.microsoft.com/en-us/entra/architecture/authenticate-applications-and-users)
- [Entra: B2B-Einladung einlösen](https://learn.microsoft.com/en-us/entra/external-id/redemption-experience)
- [Microsoft Q&A: Anonymously read and upload to publicly shared OneDrive folder](https://learn.microsoft.com/en-gb/answers/questions/1195727/anonymously-read-and-upload-to-publicly-shared-one)
- [rclone-Forum: Sync files shared in SharePoint link with password](https://forum.rclone.org/t/is-there-a-way-to-sync-files-shared-in-sharepoint-link-with-password/25943)
