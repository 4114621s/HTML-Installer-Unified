# Release Test Checklist — HTML Installer v1.0.1

## Build

- Run `BUILD-ALL.cmd` (or `.\BUILD-ALL.cmd` in PowerShell).
- Confirm the banner shows `HTML Installer 1.0.1`.
- Confirm source validation passes.
- Confirm both EXEs are created under `release`.
- Confirm single-file compression is enabled and the executables are not unexpectedly large.

## Manager installation

- Launch an EXE from Downloads or another temporary folder.
- Confirm the manager installs a permanent copy under LocalAppData.
- Delete the originally downloaded EXE and confirm the installed manager still works.
- Confirm HTML Installer appears in Windows Installed Apps.

## HTML app installation

Test all shortcut combinations:

- Desktop + Start Menu.
- Desktop only.
- Start Menu only.
- No shortcuts.

Then confirm:

- The HTML app appears separately in Windows Installed Apps with its own name and icon.
- Windows exposes Uninstall and Manage/Modify actions for the app.
- The installed HTML is stored under `content\app.html`, separate from `metadata.json`.

## Updating an existing app

- Install an HTML app, open it once so it stores some data, then install a changed HTML file with the same name.
- Confirm the installer offers update vs. install-as-new, and that update keeps the same Windows Installed Apps entry, shortcuts and stored data, with no `(2)` duplicate.
- Confirm install-as-new still creates a separate copy when chosen.
- Confirm updating a Runtime app while its window is open is refused with a clear message.

## Default browser (Browser edition)

- With Chrome (or Brave/Opera/Vivaldi) as the Windows default browser, install an app and confirm it opens in that browser, not Edge.
- Change the Windows default browser afterwards and confirm the app still opens in the browser pinned at install time.
- With Firefox as the default browser, confirm the app falls back to Edge or Chrome app mode.
- Confirm filtering extensions from the main browser profile still apply to the opened app.

## App management

- Open Manage/Modify from Windows Installed Apps.
- Confirm only the small per-app management window opens, not the full installer manager.
- Remove the Desktop shortcut and save.
- Restore the Desktop shortcut and save.
- Repeat for the Start Menu shortcut.
- Open the app from its management window.
- Remove the app from its management window.

## Browser edition

- Install and open an HTML app.
- Confirm it opens in Chromium app mode (default Chromium browser when applicable).
- Leave another normal Edge/Chrome window open, close the installed HTML app, then uninstall it.
- Confirm there is no false "app is still open" warning caused by the remaining browser process.

## Runtime edition

- Install and open an HTML app.
- Confirm it opens in a dedicated WebView2 window.
- Attempt to uninstall while its window is open and confirm a clear message asks the user to close it first.
- Launch the same Runtime app a second time and confirm the existing window is focused with no error message.
- If a suitable test machine is available, verify first-run installation on a machine without WebView2 and without internet access using the embedded offline runtime.

## Runtime isolation

- Confirm `content\app.html` loads normally.
- Confirm `metadata.json`, `icon.ico`, and `userdata` are outside the `content` directory.

## App removal

- Remove an app from HTML Installer.
- Remove an app from Windows Installed Apps.
- Confirm the Windows Installed Apps entry is gone after a successful removal.
- Confirm the icon shown in the manager does not prevent folder deletion.
- In a forced file-deletion failure test, confirm the Windows registration and shortcuts are restored rather than leaving a half-removed app.

## Removing HTML Installer

- Install at least two HTML apps.
- Remove HTML Installer through Windows Installed Apps.
- Confirm both installed HTML apps remain listed in Windows and still open.
- Open Manage/Modify for one of them and confirm its management window still works.
- Remove one app and confirm the other continues to work.
- Remove the final app and confirm the shared engine is cleaned up after the process exits.
- Confirm no empty `HTML Installer` folders remain in the Start Menu after the final removal.
- Repeat the final removal with a Hebrew Windows user name and confirm cleanup still completes.
- Run an older downloaded EXE after installing 1.0.1 and confirm it does not downgrade the installed engine.
- Select several HTML files in the manager and confirm preview folders under `%TEMP%\HTML Installer` do not accumulate.

## Non-self-contained HTML

- Select an HTML file that references neighboring local files such as `script.js` or `style.css`.
- Confirm installation is blocked with a clear explanation that a self-contained HTML file is required.

## Restart test

- Restart Windows after installing at least one app.
- Confirm the app still opens from its shortcut and from Windows Installed Apps management.
