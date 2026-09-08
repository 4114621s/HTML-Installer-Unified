param(
    [Parameter(Mandatory=$true)]
    [string]$Destination
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$Url = 'https://go.microsoft.com/fwlink/?linkid=2124701'
$MinimumBytes = 10000000

$destinationFull = [System.IO.Path]::GetFullPath($Destination)
$directory = Split-Path -Parent $destinationFull
New-Item -ItemType Directory -Force -Path $directory | Out-Null

function Test-MicrosoftInstaller([string]$Path) {
    if (-not (Test-Path $Path)) { return $false }
    $file = Get-Item $Path
    if ($file.Length -lt $MinimumBytes) { return $false }
    $signature = Get-AuthenticodeSignature -FilePath $Path
    return $signature.Status -eq 'Valid' -and $signature.SignerCertificate.Subject -match 'Microsoft'
}

if (Test-MicrosoftInstaller $destinationFull) {
    Write-Host "WebView2 offline installer already cached and verified."
    exit 0
}

Remove-Item -Force $destinationFull -ErrorAction SilentlyContinue
$temp = "$destinationFull.download"
Remove-Item -Force $temp -ErrorAction SilentlyContinue

Write-Host 'Downloading Microsoft WebView2 Evergreen Standalone Installer x64...'
try {
    Invoke-WebRequest -UseBasicParsing -Uri $Url -OutFile $temp
    if (-not (Test-MicrosoftInstaller $temp)) {
        throw 'The downloaded file is missing a valid Microsoft Authenticode signature or is unexpectedly small.'
    }
    Move-Item -Force $temp $destinationFull
    Write-Host "Verified and cached: $destinationFull"
}
catch {
    Remove-Item -Force $temp -ErrorAction SilentlyContinue
    throw "Could not prepare WebView2. Internet is required only for the first Runtime build, or place the official x64 Standalone Installer at: $destinationFull. $($_.Exception.Message)"
}
