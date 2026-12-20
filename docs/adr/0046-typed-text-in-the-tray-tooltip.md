# ADR-0046: Typed text in the tray tooltip only where Windows does not keep it

Status: Accepted · 2026-12-20 (ticket 087, decision of the user) · Amends ADR-0035; applies ADR-0011, ADR-0027

## Context
ADR-0035 shows a pending typo hint's words in the tray icon's tooltip (`as-typed → suggestion`) unless *hide hint text* is
set. ADR-0027 keeps typed content off the disk, user-data records excepted. Windows itself stores the tooltips of tray icons
in the user's registry:

- **Windows 11** keeps `InitialTooltip` for each icon (by executable and icon id) under
  `HKCU\Control Panel\NotifyIconSettings`. Measured on build 26300 with an icon of a probe: it is the tooltip the icon was
  added with the first time ever. A changed tooltip, the icon's removal and its adding again (as after a restart of
  Explorer) left it as it was. The older store below held no tooltip of the app there.
- **Windows 10** has Explorer's `IconStreams` (`HKCU\Software\Classes\Local Settings\Software\Microsoft\Windows\
  CurrentVersion\TrayNotify`), whose records hold a tooltip for each icon, known from others' reading of the format.
  Whether it is the first tooltip or the last was not measured: there is no such machine here.

## Decision
- **The tooltip holds a hint's words only on Windows 11 22H2 (build 22621) and later.** On an older Windows the icon shows
  the hint as everywhere, and the tooltip says only that there may be a typo, as with *hide hint text* set.
- **The icon is never added with a hint's words:** what the tray shows first leaves a pending hint out; the next change
  shows it.

## Consequences
- On Windows 10 the user learns that a hint is pending, not what it suggests; the hotkeys accept it as elsewhere. A
  measurement on Windows 10 that finds only the first tooltip kept would allow the words there, by a new ADR.
- What Windows keeps is not documented and may change with a release: the E2E sentinel test also searches both registry keys
  for the hint's words (ticket 087), on the Windows it runs on.
