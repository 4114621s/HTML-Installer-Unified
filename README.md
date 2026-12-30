# HTML Installer Unified

## Download / הורדה

**[Download the latest release](https://github.com/4114621s/HTML-Installer-Unified/releases/latest)**

כלי חינמי שהופך קובץ HTML עצמאי ליישום Windows רגיל: אייקון משלו, קיצורי דרך בשולחן העבודה ובתפריט התחל, רישום נפרד ב"יישומים מותקנים" והסרה נקייה. מתאים לכל מי שיש לו קובץ HTML שעובד לבד ורוצה אותו כמו תוכנה אמיתית, בלי שרת ובלי חשבון.

שתי מהדורות להורדה:

- **HTML-Installer-Browser.exe** — היישום נפתח כחלון אפליקציה בדפדפן ברירת המחדל (Chrome, Edge, Brave ודומיהם), בפרופיל הראשי, כך שתוספי סינון ממשיכים לעבוד.
- **HTML-Installer-Runtime.exe** — היישום נפתח בחלון עצמאי משלו (WebView2), כולל מתקין WebView2 לעבודה בלי אינטרנט.

הקבצים אינם חתומים בחתימה דיגיטלית, לכן Windows עלול להציג אזהרת SmartScreen. כדי להמשיך: **More info > Run anyway**. תקינות הקבצים ניתנת לאימות מול `SHA256SUMS.txt` בדף ההורדה.

רישיון: [MIT](LICENSE) — חופשי לשימוש, שינוי והפצה, עם שמירת שם היוצר.

---

HTML Installer Unified turns a self-contained local HTML file into a Windows app-like experience.

One shared source tree builds two separate Windows executables:

- **Browser** — opens the installed HTML in Chromium app mode, in the user's default browser when it is Chromium-based (Edge, Chrome, Brave, Opera, Vivaldi), otherwise in Edge or Chrome.
- **Runtime** — opens the installed HTML in a dedicated WebView2 window and bundles the official WebView2 Evergreen Standalone Installer for offline deployment when WebView2 is not already installed.

> Public release: **v1.0.1**
>
> The current application UI is Hebrew. Repository documentation and build tooling are in English.

## Key behavior

- One shared Core / Windows / UI codebase for both editions.
- Each installed HTML app appears separately in **Windows Installed Apps** with its own name, icon, uninstall action, and Manage/Modify action.
- During installation, the user can choose Desktop and/or Start Menu shortcuts.
- Installing an HTML file with the same name as an existing app offers to **update the existing app** (keeping its data, shortcuts and registration) instead of silently creating a duplicate; installing as a separate copy remains possible.
- The Browser edition pins the browser chosen at install time per app, so changing the Windows default browser later does not disconnect an app from its browser-profile data. Apps installed before 1.0.1 are pinned on first launch. The main browser profile is used on purpose, so filtering extensions still apply; app data therefore lives in that browser profile and is not removed when the app is uninstalled.
- A second launch of a Runtime app focuses the already-open window instead of showing an error.
- An old downloaded EXE cannot silently downgrade a newer installed engine; engine replacement is atomic with a backup.
- Removing the last app also removes the now-empty Start Menu folders. WebView2 Runtime, when installed, remains as a shared Microsoft component.
- Removing HTML Installer itself does **not** remove already-installed HTML apps. The shared engine remains only while installed apps still need it.
- Runtime exposes only the app's isolated `content` folder to WebView2 and uses `DenyCors` for host-folder mapping.
- Browser does not use Chromium PID tracking or a `running.lock`, avoiding false "app is still open" results caused by browser process reuse.
- No PWA layer, localhost server, Taskbar helper, legacy LNK migration, or headless-browser icon conversion.
- Release builds are self-contained, single-file, and compressed.

## Requirements for building

- Windows x64
- .NET 10 SDK
- Internet access for the first Runtime build so the official Microsoft WebView2 Evergreen Standalone Installer can be downloaded and verified. After it is cached under `vendor/WebView2`, later local Runtime builds can reuse it.

The produced applications themselves are designed to run offline. HTML content that references online APIs, CDNs, fonts, images, or other remote resources will still require network access for those resources.

## Build

Build both editions:

```cmd
BUILD-ALL.cmd
```

Build only Browser:

```cmd
BUILD-BROWSER.cmd
```

Build only Runtime:

```cmd
BUILD-RUNTIME.cmd
```

From PowerShell, prefix the script name with `./` or `.\`, for example:

```powershell
.\BUILD-ALL.cmd
```

## Output

Build scripts leave only the final distribution executables in `release`:

```text
release/
  HTML-Installer-Browser.exe
  HTML-Installer-Runtime.exe
```

Temporary publish directories are created under `%TEMP%` and removed after the build.

The EXE files are self-installing. No separate `INSTALL.cmd` is required for distribution.

## Repository structure

```text
src/
  HtmlInstaller.Core      Shared metadata, paths, inspection and product definitions
  HtmlInstaller.Windows   Windows installation, registry, shortcuts and icons
  HtmlInstaller.UI        Shared WPF user interface and per-app management window
  HtmlInstaller.Browser   Browser-specific launch engine
  HtmlInstaller.Runtime   WebView2-specific launch engine

tests/
  HtmlInstaller.Core.Tests  Dependency-free Core unit tests (dotnet run)

tools/
  validate-source.ps1     Architecture and regression guardrails
  prepare-webview2.ps1    Downloads and verifies the official WebView2 offline installer

.github/workflows/
  build.yml               Windows CI build for both editions
```

## GitHub Actions

Every push and pull request runs the Core tests and a Windows build using the same `BUILD-ALL.cmd` used locally.

Run the Core tests locally with:

```cmd
dotnet run --project tests/HtmlInstaller.Core.Tests/HtmlInstaller.Core.Tests.csproj
```

The workflow uploads only two artifacts:

- `HTML-Installer-Browser-win-x64`
- `HTML-Installer-Runtime-win-x64`

Generated build output and the downloaded WebView2 installer are excluded from Git through `.gitignore`.

## HTML input requirements

The installer is intentionally designed around a **single self-contained HTML file**.

If the HTML refers to local neighboring files such as:

```html
<script src="script.js"></script>
<link rel="stylesheet" href="style.css">
<img src="logo.png">
```

the installation should be blocked and the HTML should first be exported as a self-contained file.

## Release verification

Before distributing a build, run through [`TEST-CHECKLIST.md`](TEST-CHECKLIST.md).

## Code signing

The project does not include a code-signing certificate. Unsigned EXEs may trigger Microsoft SmartScreen warnings on unfamiliar machines. For broad public distribution, signing the release executables is recommended.
