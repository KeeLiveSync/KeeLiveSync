# Änderungsprotokoll

Deutsche Fassung von [CHANGELOG.md](CHANGELOG.md), ab Version 0.5.1. Jede Version braucht hier einen Abschnitt
`## [x.y.z]`; die Release-Action hängt ihn an die englischen Versionshinweise an.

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
