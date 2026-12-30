$ErrorActionPreference = 'Stop'
$Root = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$Source = Join-Path $Root 'src'
$errors = New-Object System.Collections.Generic.List[string]

function Fail([string]$Message) { $errors.Add($Message) }
function Search-Source([string]$Pattern) {
    return Get-ChildItem $Source -Recurse -File -Include *.cs,*.xaml,*.csproj | Select-String -Pattern $Pattern -SimpleMatch -ErrorAction SilentlyContinue
}

# Architecture guardrails: keep the product small and predictable.
if (Search-Source 'TaskbarHelpWindow') { Fail 'Taskbar helper returned.' }
if (Search-Source 'LegacyShortcutImporter') { Fail 'Legacy LNK migration returned.' }
if (Search-Source 'SimpleLogger.Error') { Fail 'Invalid SimpleLogger.Error call found.' }
if (Search-Source 'CopyDirectory(') { Fail 'Manager must copy only its EXE, never a whole source directory.' }
if (Search-Source 'HttpListener') { Fail 'Local HTTP/PWA server code returned.' }
if (Search-Source 'ServiceWorker') { Fail 'PWA service worker code returned.' }
if (Search-Source 'CoreWebView2HostResourceAccessKind.Allow') { Fail 'Runtime mapping must not use Allow; use DenyCors.' }

$runtimeWindow = Join-Path $Source 'HtmlInstaller.Runtime\RuntimeAppWindow.xaml.cs'
if (-not (Select-String -Path $runtimeWindow -Pattern 'CoreWebView2HostResourceAccessKind.DenyCors' -SimpleMatch -Quiet)) {
    Fail 'Runtime does not enforce DenyCors.'
}
if (-not (Select-String -Path $runtimeWindow -Pattern 'GetAppContentFolder' -SimpleMatch -Quiet)) {
    Fail 'Runtime must map only the isolated app content folder.'
}

$browserEngine = Join-Path $Source 'HtmlInstaller.Browser\BrowserEngine.cs'
if (Select-String -Path $browserEngine -Pattern 'running.lock' -SimpleMatch -Quiet) {
    Fail 'Browser must not use PID/running.lock tracking; Chromium process handoff makes it unreliable.'
}

$manager = Join-Path $Source 'HtmlInstaller.Windows\ManagerInstallationService.cs'
if (-not (Select-String -Path $manager -Pattern 'CopyExeAtomically(currentExe, _paths.InstalledExePath)' -SimpleMatch -Quiet)) {
    Fail 'Manager EXE-only atomic copy rule is missing.'
}
if (Select-String -Path $manager -Pattern 'File.Copy(currentExe, _paths.InstalledExePath, true)' -SimpleMatch -Quiet) {
    Fail 'Manager must copy atomically via temp file and rename, not overwrite in place.'
}
if (-not (Select-String -Path $manager -Pattern 'installedAppCount > 0 || IsManagerRegistered' -SimpleMatch -Quiet)) {
    Fail 'Shared engine cleanup is not protected while installed apps still exist.'
}

$appService = Join-Path $Source 'HtmlInstaller.Windows\HtmlAppService.cs'
if (-not (Select-String -Path $appService -Pattern 'GetAppContentFolder' -SimpleMatch -Quiet)) { Fail 'Isolated content storage is missing.' }
if (-not (Select-String -Path $appService -Pattern 'UpdateShortcuts' -SimpleMatch -Quiet)) { Fail 'Per-app shortcut management is missing.' }

$appRegistry = Join-Path $Source 'HtmlInstaller.Windows\InstalledAppRegistryService.cs'
if (-not (Test-Path $appRegistry)) { Fail 'Per-app Windows Installed Apps registration service is missing.' }
else {
    if (-not (Select-String -Path $appRegistry -Pattern 'ModifyPath' -SimpleMatch -Quiet)) { Fail 'Installed app Manage/Modify action is missing.' }
    if (-not (Select-String -Path $appRegistry -Pattern '--uninstall-app=' -SimpleMatch -Quiet)) { Fail 'Installed app uninstall action is missing.' }
}

$manageWindow = Join-Path $Source 'HtmlInstaller.UI\AppManagementWindow.xaml'
if (-not (Test-Path $manageWindow)) { Fail 'Dedicated per-app management window is missing.' }

foreach ($appStartup in @(
    (Join-Path $Source 'HtmlInstaller.Browser\App.xaml.cs'),
    (Join-Path $Source 'HtmlInstaller.Runtime\App.xaml.cs'))) {
    if (Select-String -Path $appStartup -Pattern 'service.RemoveAll();' -SimpleMatch -Quiet) {
        Fail 'Manager uninstall must not delete installed HTML apps.'
    }
    if (-not (Select-String -Path $appStartup -Pattern 'new AppManagementWindow' -SimpleMatch -Quiet)) {
        Fail 'Windows Manage/Modify must open the dedicated app management window.'
    }
}

$ui = Join-Path $Source 'HtmlInstaller.UI\MainWindow.xaml'
if (-not (Select-String -Path $ui -Pattern 'DesktopShortcutCheckBox' -SimpleMatch -Quiet)) { Fail 'Desktop shortcut choice is missing.' }
if (-not (Select-String -Path $ui -Pattern 'StartMenuShortcutCheckBox' -SimpleMatch -Quiet)) { Fail 'Start Menu shortcut choice is missing.' }
if (Select-String -Path $ui -Pattern 'Source="{Binding IconPath}"' -SimpleMatch -Quiet) { Fail 'UI is binding directly to icon.ico and may lock it.' }

# Count matching lines rather than MatchInfo.Matches.
$build = Join-Path $Root 'BUILD-ALL.cmd'
$compressionCount = @(Select-String -Path $build -Pattern '-p:EnableCompressionInSingleFile=true' -SimpleMatch).Count
if ($compressionCount -lt 2) { Fail 'Single-file compression must be enabled for Browser and Runtime.' }

foreach ($project in @('HtmlInstaller.Core','HtmlInstaller.Windows','HtmlInstaller.UI','HtmlInstaller.Browser','HtmlInstaller.Runtime')) {
    $globals = Join-Path $Source "$project\GlobalUsings.cs"
    if (-not (Test-Path $globals)) {
        Fail "$project is missing GlobalUsings.cs."
        continue
    }
    if (-not (Select-String -Path $globals -Pattern 'global using System.IO;' -SimpleMatch -Quiet)) {
        Fail "$project is missing explicit global System.IO using."
    }
}

$browserProject = Get-Content (Join-Path $Source 'HtmlInstaller.Browser\HtmlInstaller.Browser.csproj') -Raw
$runtimeProject = Get-Content (Join-Path $Source 'HtmlInstaller.Runtime\HtmlInstaller.Runtime.csproj') -Raw
foreach ($shared in @('HtmlInstaller.Core','HtmlInstaller.Windows','HtmlInstaller.UI')) {
    if ($browserProject -notmatch [regex]::Escape($shared)) { Fail "Browser does not reference shared $shared." }
    if ($runtimeProject -notmatch [regex]::Escape($shared)) { Fail "Runtime does not reference shared $shared." }
}

if ($errors.Count -gt 0) {
    Write-Host ''
    Write-Host 'SOURCE VALIDATION FAILED:' -ForegroundColor Red
    foreach ($e in $errors) { Write-Host " - $e" -ForegroundColor Red }
    exit 1
}

Write-Host 'Source validation passed.' -ForegroundColor Green
