# Changelog

## 1.0.1

- Installing an HTML file with an existing app name now offers to update that app in place (data, shortcuts and registration preserved) instead of creating a duplicate.
- Browser edition opens apps in the default Chromium browser (Edge/Chrome/Brave/Opera/Vivaldi) with Edge/Chrome fallback, pinned per app at install time.
- Second launch of a Runtime app focuses the open window instead of showing an error.
- Preview icon folders are cleaned up instead of leaking under `%TEMP%`; `icon-256.png` is no longer written.
- Engine cleanup script passes paths via environment variables, so Hebrew user names, spaces and `%` in paths are safe; PID matching is exact.
- App ids are validated as GUIDs before any file/registry path is built from them.
- Apps with missing/corrupt metadata can be fully removed (registration, shortcuts, data) instead of leaving orphans; shortcut deletion failures are reported, not hidden.
- Manager/engine updates check versions (no silent downgrade) and replace the EXE atomically with a backup.
- Empty Start Menu folders are removed after the last app/manager removal; the log file rotates at 1 MB.
- Core unit tests added and run in CI.

## 1.0.0

Initial public release.

- Shared source tree for Browser and Runtime editions.
- Self-contained compressed Windows EXEs.
- Per-app Windows Installed Apps registration and management.
- User-selectable Desktop and Start Menu shortcuts.
- Browser app-mode launcher.
- Offline-capable WebView2 Runtime edition.
- Shared-engine preservation while installed HTML apps remain.
- Source validation guardrails and Windows GitHub Actions build.
