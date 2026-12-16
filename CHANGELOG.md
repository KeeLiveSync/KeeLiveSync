# Changelog

All notable changes to KeeLiveSync are documented in this file.
The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Fixed
- Setup: starts in English if Windows uses a language other than German or English (previously in German).

## [0.6.2] – 2026-12-12

### Added
- Other plugins can see whether KeeLiveSync is still opening databases after unlocking (`KeeLiveSync.UnlockStatus`), so
  that KeePassFerry can wait for the last one before it looks for a passkey.

### Changed
- Options: the checkmark now has its own column, **Unlock automatically**, and also applies after locking:
  unlocking one database unlocks all checked ones, first those with Windows Hello, then KeePass asks for the master
  keys of the others. KeePass asks for the top checked database first, no matter which linked tab was active.
  Canceling a prompt skips that database and continues with the next one.
- Linked databases without the checkmark remain available as locked tabs; click the tab to unlock one. Databases that
  are no longer needed can be unlinked in the options.

## [0.6.1] – 2026-12-08

### Changed
- Setup: closes only the KeePass of the selected folder in the current Windows session (like File → Exit);
  other KeePass instances, for example a portable one, keep running. "Start KeePass" is offered at the end only if
  Setup closed KeePass itself.

### Fixed
- Windows Hello: if KeePass is minimized or in the notification area, the prompt appears in the middle of the screen
  with the active window (otherwise the screen with the mouse pointer) instead of in the top left corner.
- Windows Hello: signing in with a passkey while the database is locked (KeePassFerry) waits for the confirmation; the
  passkey window of Windows no longer appears at the same time. If you cancel Windows Hello there, the passkeys of
  Windows follow right away; KeePass asks for the master key only if you unlock in KeePass itself.
- Windows Hello: if KeePass asks for the master key of an open database, for example before exporting, it shows its
  own prompt again.

## [0.6.0] – 2026-12-06

### Added
- Windows Hello for linked databases: one confirmation with face, fingerprint or PIN unlocks every linked
  database with a saved key – when KeePass starts and after it was locked; the active tab stays active.
  After the first unlock with the master key, KeeLiveSync offers this once per database; it can be turned
  on or off under Options → Databases. The master keys are stored encrypted in the Windows Credential
  Manager, protected by a device-bound Windows Hello key (approach of KeePassWinHello).
- Start of KeePass: under Options → Databases, a checkmark sets which linked databases open when KeePass starts;
  they open together with one Windows Hello confirmation, in the order of the list ("Move up", "Move down"), and
  the top one is in front; open tabs follow a new order as soon as the options are closed. Each person sets this
  on their own PC. New links are checked; of existing ones, the database KeePass used last.
- Options in three tabs: Accounts, Databases, Settings.
- Options: "Windows Hello" shows for how many databases it is turned on; "Remove keys …" deletes all saved keys.

### Fixed
- Setup: if KeePass of another Windows user still has the plugin loaded, the setup no longer fails with "access
  denied". It renames the file in use; that KeePass keeps running and loads the new version on its next start.
- Setup: after a notice, your own KeePass is closed (like File → Exit) even if KeePass of another Windows user is running;
  previously the setup then closed none and copied the plugin while KeePass was still open.

### Changed
- A key that KeePassWinHello stored for a linked database is taken over the next time the database is open;
  KeePassWinHello then no longer asks for this database.

## [0.5.2] – 2026-12-05

### Added
- "What's new in version …" in the status indicator menu and "What's new" in the options open the release notes
  of the running version at any time.

### Changed
- Notices are only as wide as their content needs (280 to 380 px).
- The "KeeLiveSync was updated" notice says "Version … is installed." and stays until it is closed, so
  "What's new" can still be clicked.
- Setup: smaller window; the update starts on a page with the KeeLiveSync logo and "Install" instead of the
  "Ready to Install" page; all setup texts describe the plugin installation. The folder page shows the exact
  target folder of the plugin below the KeePass folder.
- Release notes: the link to the German version jumps there.
- The release contains only one setup, `KeeLiveSync-Setup.exe`.

### Fixed
- Setup: a running KeePass is also recognized and closed on the first installation, when KeeLiveSync was not
  installed yet.

## [0.5.1] – 2026-12-05

### Added
- Setup (`KeeLiveSync-Setup.exe`): finds KeePass (installed or portable), closes it if it uses KeeLiveSync,
  replaces the plugin and offers to start KeePass again. No entry in the Windows list of apps.
- Updates with one click: KeeLiveSync checks for new versions at startup and once a day (option "Check for
  new versions automatically", also "Check now"). A new version appears in the status indicator; "Update to
  version …" downloads the setup and starts it only if the signed checksums match and the version is newer.
- The status indicator menu also offers "Open from the cloud …" and is shown without an open cloud database.

### Changed
- The status indicator shows ▾ and a hand cursor, so it is clear that it opens a menu.

## [0.5.0] – 2026-12-05

### Added
- Guest access: a personal Microsoft account that an organization has invited ("Specific people") can open
  databases from that organization's OneDrive (Microsoft 365). Pasting such a link offers "Sign in as a guest
  at <organization>"; an existing guest account for that organization is used automatically.
- Guest accounts are shown as "address · guest at <organization>", with the organization's display name.
- When an organization removes the guest, KeeLiveSync says so and offers "Sign in as a guest again"; after a
  new invitation the linked databases move to the new guest account.
- Shared links are checked for write access: links that only allow viewing ("Can view") or block downloading
  are rejected with a clear message, because KeeLiveSync has to upload changes.
- Clear messages for links from a personal OneDrive opened with an organization account, and for
  "People in the organization" links opened as a guest.

### Changed
- Messages for a wrong account in the sign-in tab ask to sign in with the right account.
- "Access denied" while syncing mentions read-only sharing as a possible cause.

## [0.4.2] – 2026-12-05

### Added
- "Add account" first offers the Microsoft accounts already used on this PC (or a typed address); Microsoft
  then suggests exactly this account.
- Organizations where users may not consent to apps themselves: an administrator can grant approval for the
  whole organization as a separate step, after which the user's sign-in continues.
- Shared folder links list their databases directly in the "Shared link" tab, with a refresh button (and F5).
  An empty shared folder says who should put a database there.
- Clear notice when a personal account pastes a link from an organization's OneDrive (Microsoft 365).

### Changed
- The browser tab used for signing in shows the result (done or the reason it failed) instead of
  "connection refused".
- Errors in the "Shared link" tab are shown in full below the link; each tab keeps its own status line.

### Fixed
- "Anyone" links from a personal OneDrive were rejected ("no access") for accounts that had never opened
  the link in a browser.
- Long links copied from the browser's address bar (SharePoint redirect form) failed with "Invalid URL".
- Accounts without their own OneDrive (no licence, administrators) can sign in and open shared links.
- Signing in with a different account than the one requested no longer saves it (work and school accounts);
  other addresses of the same personal Microsoft account (e.g. outlook.de and outlook.com) are accepted.
- Closing the sign-in tab without signing in no longer shows an error.
- While a dialog delays merging, further push notifications no longer download the database again; after
  the dialog closes, the current cloud version is fetched instead of the one downloaded earlier.

## [0.4.1] – 2026-11-04

### Added
- Open dialog: "Sign out account" lists every signed-in account (with confirmation); the current account
  is shown in bold.
- Open dialog: refresh button (and F5) reloads the current folder and keeps scroll position and selection.

### Changed
- The Microsoft sign-in page now shows the app as "KeeLiveSync" from a verified publisher.

## [0.4.0] – 2026-11-04

### Added
- One notice per sync with the titles of new, changed, deleted and restored entries (including the
  group path) and the Microsoft account that saved them.
- "Show" lists exactly these entries across all groups, like search results; the status bar explains
  how to return. The group tree is left as it is.
- "Recent changes" in the status bar menu: the last 20 syncs with time, database, person and counts;
  a click shows the notice again. Kept in memory only – entry titles are never written to disk.
- While KeePass is minimized or in the tray, notices are collected and shown as one summary when the
  window is restored.

### Changed
- Notices stack instead of covering each other and stay open while the mouse is over them.
- Entry titles in notices are quoted; changes from your own account on another device are labelled as such.

## [0.3.0] – 2026-11-04

### Added
- Notice when a database cannot be synced – also for databases in a background tab – with a clear cause
  instead of technical error messages, and a button to go to the database.
- When the master key was changed on another device: notice "New master key" with "Reopen" – closes the
  database, refreshes the local copy from the cloud and asks for the new key. Changes that could not be
  uploaded are kept as a backup file.
- New entries from others are highlighted for a few seconds; the notice offers "Show" to jump to them.
- README: recommendation to protect cloud databases with a key file or hardware key.

### Changed
- The log states why the entry list was not updated in place (database in a background tab, search view).

### Tested
- OneDrive for Business (Microsoft 365 account), two databases from two accounts at the same time, and
  KeeAutoExec (Auto-Open) with password and key file.

## [0.2.1] – 2026-11-04

### Fixed
- Sync failed with "You cannot get the content of the current version" (400) when OneDrive's version IDs
  did not match the cTag counter. Skipped versions are now selected from the version history by their
  modification time, and a problem with this extra step no longer stops the normal sync.

## [0.2.0] – 2026-11-04

### Added
- User interface in French, Spanish, Italian, Dutch and Polish (machine translation by the authors –
  corrections welcome). The language follows KeePass; missing texts fall back to English.
- Language files are embedded in the DLL (`src/KeeLiveSync/Languages/*.json`); `tools/i18n.py` adds new
  texts and checks every language file (missing texts, placeholders) – also in the release build.

### Changed
- Dates and times follow the display language.
- Buttons in the options dialog grow with longer translations.

## [0.1.2] – 2026-11-04

### Changed
- The project moved to its own GitHub organization: https://github.com/KeeLiveSync/KeeLiveSync
- The update information is now `version.txt` (signed as before); KeePass checks the new address.

## [0.1.1] – 2026-11-04

### Security
- The update information (`keepass.version`) is now signed with the KeeLiveSync release key; KeePass
  rejects unsigned or modified files instead of announcing a wrong version.
- Releases are built by GitHub Actions and published only after an offline signature of
  `SHA256SUMS.txt` (`SHA256SUMS.txt.sig`, RSA/SHA-256).

### Added
- Release package `KeeLiveSync-<version>.zip` with license, readme and changelog.

## [0.1.0] – 2026-11-04

First public version.

### Added
- Open databases from Microsoft OneDrive via **File → Open → Open from the cloud (KeeLiveSync)**:
  browse your OneDrive (folders and `.kdbx` only, scroll position kept when going back) or paste a
  sharing link to a file or folder.
- Local cache: databases open instantly; the cloud version is checked afterwards.
- Live updates through Microsoft Graph push notifications (socket.io); the subscription is renewed
  automatically.
- Merging with KeePass' own synchronization; the entry list is updated row by row without greying out
  and keeps scroll position and selection.
- Uploads with `If-Match`; on 412 the newer cloud version is merged and the upload repeated.
- Restore of changes overwritten by other apps by merging skipped versions from the OneDrive version
  history (up to 10).
- Option "Save and upload changes immediately" (on by default), including saving before KeePass would
  ask on close.
- Pending uploads are finished in the background when a database or KeePass is closed.
- Incoming changes wait while a dialog is open and are merged afterwards.
- Quiet save raises KeePass triggers and `FileSaving`/`FileSaved` for other plugins.
- Several databases and Microsoft accounts at the same time.
- Status indicator in the KeePass status bar, notices for applied changes and expired sign-ins.
- Options dialog: accounts, linked databases, sync and notification settings, detailed log (24 h).
- Update check through KeePass (`keepass.version`).
- German and English UI.

[Unreleased]: https://github.com/KeeLiveSync/KeeLiveSync/compare/v0.6.2...HEAD
[0.6.2]: https://github.com/KeeLiveSync/KeeLiveSync/compare/v0.6.1...v0.6.2
[0.6.1]: https://github.com/KeeLiveSync/KeeLiveSync/compare/v0.6.0...v0.6.1
[0.6.0]: https://github.com/KeeLiveSync/KeeLiveSync/compare/v0.5.2...v0.6.0
[0.5.2]: https://github.com/KeeLiveSync/KeeLiveSync/compare/v0.5.1...v0.5.2
[0.5.1]: https://github.com/KeeLiveSync/KeeLiveSync/compare/v0.5.0...v0.5.1
[0.5.0]: https://github.com/KeeLiveSync/KeeLiveSync/compare/v0.4.2...v0.5.0
[0.4.2]: https://github.com/KeeLiveSync/KeeLiveSync/compare/v0.4.1...v0.4.2
[0.4.1]: https://github.com/KeeLiveSync/KeeLiveSync/compare/v0.4.0...v0.4.1
[0.4.0]: https://github.com/KeeLiveSync/KeeLiveSync/compare/v0.3.0...v0.4.0
[0.3.0]: https://github.com/KeeLiveSync/KeeLiveSync/compare/v0.2.1...v0.3.0
[0.2.1]: https://github.com/KeeLiveSync/KeeLiveSync/compare/v0.2.0...v0.2.1
[0.2.0]: https://github.com/KeeLiveSync/KeeLiveSync/compare/v0.1.2...v0.2.0
[0.1.2]: https://github.com/KeeLiveSync/KeeLiveSync/compare/v0.1.1...v0.1.2
[0.1.1]: https://github.com/KeeLiveSync/KeeLiveSync/compare/v0.1.0...v0.1.1
[0.1.0]: https://github.com/KeeLiveSync/KeeLiveSync/releases/tag/v0.1.0
