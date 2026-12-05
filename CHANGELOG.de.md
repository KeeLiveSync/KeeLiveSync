# Änderungsprotokoll

Deutsche Fassung von [CHANGELOG.md](CHANGELOG.md), ab Version 0.5.1. Jede Version braucht hier einen Abschnitt
`## [x.y.z]`; die Release-Action hängt ihn an die englischen Versionshinweise an.

## [Unreleased]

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
