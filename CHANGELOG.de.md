# Änderungsprotokoll

Deutsche Fassung von [CHANGELOG.md](CHANGELOG.md), ab Version 0.5.1. Jede Version braucht hier einen Abschnitt
`## [x.y.z]`; die Release-Action hängt ihn an die englischen Versionshinweise an.

## [Unreleased]

### Behoben
- Setup: startet auf Englisch, wenn Windows weder auf Deutsch noch auf Englisch eingestellt ist (bisher auf Deutsch).

## [0.6.2] – 2026-12-12

### Neu
- Andere Plugins erkennen, ob KeeLiveSync nach dem Entsperren noch Datenbanken öffnet (`KeeLiveSync.UnlockStatus`);
  KeePassFerry kann damit auf die letzte warten, bevor es nach einem Passkey sucht.

### Geändert
- Optionen: Der Haken hat jetzt eine eigene Spalte **Automatisch entsperren** und gilt auch nach
  dem Sperren: Beim Entsperren einer Datenbank werden alle angehakten entsperrt, zuerst die mit Windows Hello; danach
  fragt KeePass die Hauptschlüssel der übrigen ab. Zuerst kommt die oberste angehakte Datenbank, egal welcher
  verknüpfte Tab beim Sperren aktiv war. Wird eine Abfrage abgebrochen, folgt die nächste Datenbank.
- Verknüpfte Datenbanken ohne Haken bleiben als gesperrter Tab verfügbar und werden per Klick auf den Tab entsperrt. Wird
  eine Datenbank nicht mehr benötigt, lässt sich die Verknüpfung in den Optionen lösen.

## [0.6.1] – 2026-12-08

### Geändert
- Setup: schließt nur das KeePass des gewählten Ordners in der aktuellen Windows-Sitzung (wie Datei → Beenden);
  andere KeePass-Instanzen, etwa ein portables, laufen weiter. „KeePass starten“ gibt es am Ende nur, wenn das
  Setup KeePass selbst geschlossen hat.

### Behoben
- Windows Hello: Ist KeePass minimiert oder im Infobereich, erscheint die Abfrage in der Mitte des Bildschirms mit dem
  aktiven Fenster (sonst des Bildschirms mit der Maus) statt links oben.
- Windows Hello: Eine Passkey-Anmeldung bei gesperrter Datenbank (KeePassFerry) wartet auf die Bestätigung; das
  Passkey-Fenster von Windows erscheint nicht mehr gleichzeitig. Brichst du Windows Hello dort ab, folgen gleich die
  Passkeys von Windows; nach dem Hauptschlüssel fragt KeePass nur, wenn du in KeePass selbst entsperrst.
- Windows Hello: Fragt KeePass den Hauptschlüssel einer geöffneten Datenbank ab, zum Beispiel vor dem Exportieren,
  erscheint wieder die Abfrage von KeePass.

## [0.6.0] – 2026-12-06

### Neu
- Windows Hello für verknüpfte Datenbanken: Eine Bestätigung mit Gesicht, Fingerabdruck oder PIN entsperrt alle
  verknüpften Datenbanken mit gespeichertem Schlüssel – beim Start von KeePass und nach dem Sperren; der aktive
  Tab bleibt aktiv. Nach dem ersten Entsperren mit dem Hauptschlüssel bietet KeeLiveSync das je Datenbank einmal
  an; ein- und ausschalten lässt es sich unter Optionen → Datenbanken. Die Hauptschlüssel liegen verschlüsselt in der
  Windows-Anmeldeinformationsverwaltung, geschützt durch einen gerätegebundenen Windows-Hello-Schlüssel (Vorgehen
  wie bei KeePassWinHello).
- Start von KeePass: Unter Optionen → Datenbanken legt ein Haken fest, welche verknüpften Datenbanken beim Start
  öffnen; sie öffnen zusammen mit einer Windows-Hello-Bestätigung in der Reihenfolge der Liste („Nach oben“,
  „Nach unten“), die oberste ist im Vordergrund; offene Tabs folgen einer neuen Reihenfolge, sobald die Optionen
  geschlossen werden. Das stellt jede Person auf ihrem PC ein. Neue Verknüpfungen sind angehakt; von vorhandenen
  die zuletzt verwendete Datenbank.
- Optionen in drei Reitern: Konten, Datenbanken, Einstellungen.
- Optionen: „Windows Hello“ zeigt, für wie viele Datenbanken es eingeschaltet ist; „Schlüssel löschen …“ entfernt
  alle gespeicherten Schlüssel.

### Behoben
- Setup: Hat das KeePass eines anderen Windows-Benutzers das Plugin noch geladen, scheitert das Setup nicht mehr
  mit „Zugriff verweigert“. Es benennt die belegte Datei um; dieses KeePass läuft weiter und lädt beim nächsten
  Start die neue Version.
- Setup: Das eigene KeePass wird nach einem Hinweis geschlossen (wie Datei → Beenden), auch wenn das KeePass eines anderen
  Windows-Benutzers läuft; bisher schloss das Setup dann keines und kopierte das Plugin bei offenem KeePass.

### Geändert
- Einen Schlüssel, den KeePassWinHello für eine verknüpfte Datenbank gespeichert hat, übernimmt KeeLiveSync beim
  nächsten Öffnen der Datenbank; KeePassWinHello fragt für diese Datenbank dann nicht mehr.

## [0.5.2] – 2026-12-05

### Neu
- „Neuerungen in Version …“ im Menü der Statusanzeige und „Neuerungen“ in den Optionen öffnen jederzeit die
  Versionshinweise der laufenden Version.

### Geändert
- Einblendungen sind nur so breit, wie ihr Inhalt es braucht (280 bis 380 px).
- Die Einblendung „KeeLiveSync wurde aktualisiert“ meldet „Version … ist installiert.“ und bleibt stehen, bis sie
  geschlossen wird, damit „Neuerungen“ noch angeklickt werden kann.
- Setup: kleineres Fenster; das Update beginnt auf einer Seite mit dem KeeLiveSync-Logo und „Installieren“ statt
  auf der Seite „Bereit zur Installation“; alle Texte im Setup beschreiben die Installation des Plugins. Die
  Ordnerseite zeigt unter dem KeePass-Ordner den genauen Zielordner des Plugins.
- Versionshinweise: Der Link zur deutschen Fassung springt dorthin.
- Das Release enthält nur noch ein Setup, `KeeLiveSync-Setup.exe`.

### Behoben
- Setup: Ein laufendes KeePass wird auch bei der ersten Installation erkannt und geschlossen, wenn KeeLiveSync
  noch nicht installiert war.

## [0.5.1] – 2026-12-05

### Neu
- Setup (`KeeLiveSync-Setup.exe`): findet KeePass (installiert oder portabel), schließt es, wenn es KeeLiveSync
  verwendet, ersetzt das Plugin und bietet an, KeePass wieder zu starten. Kein Eintrag in der Windows-Liste der Apps.
- Updates mit einem Klick: KeeLiveSync sucht beim Start und einmal täglich nach neuen Versionen (Option
  „Automatisch nach neuen Versionen suchen“, dazu „Jetzt suchen“). Eine neue Version erscheint in der
  Statusanzeige unten rechts; „Auf Version … aktualisieren …“ lädt das Setup und startet es nur, wenn die
  signierten Prüfsummen stimmen und die Version neuer ist.
- Das Menü der Statusanzeige bietet auch „Aus der Cloud öffnen …“ und ist auch ohne geöffnete Cloud-Datenbank da.

### Geändert
- Die Statusanzeige zeigt ▾ und eine Hand als Mauszeiger, damit klar ist, dass sie ein Menü öffnet.
