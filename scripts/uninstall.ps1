param(
    [switch]$KeepConfig
)

$ErrorActionPreference = 'Stop'

$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = New-Object Security.Principal.WindowsPrincipal($identity)
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Please run Uninstall.bat (or run PowerShell as Administrator).'
}

$InstallDir = 'C:\Program Files\VidyasagarEyeCare'
$DataDir = Join-Path $env:ProgramData 'VidyasagarEyeCare'
$TaskName = 'VidyasagarEyeCare'

Write-Host '=== Vidyasagar EyeCare Uninstaller ===' -ForegroundColor Cyan

# Stop running instances
Get-Process -Name 'VsaEyeCare' -ErrorAction SilentlyContinue | ForEach-Object {
    Write-Host "Stopping process (PID $($_.Id))..."
    Stop-Process -Id $_.Id -Force -ErrorAction SilentlyContinue
}
Start-Sleep -Milliseconds 300

# Remove Scheduled Task
& schtasks.exe /Query /TN $TaskName >$null 2>&1
if ($LASTEXITCODE -eq 0) {
    & schtasks.exe /Delete /TN $TaskName /F | Out-Null
    Write-Host "Removed Scheduled Task '\$TaskName'."
}

# Remove install folder
if (Test-Path $InstallDir) {
    Remove-Item -Path $InstallDir -Recurse -Force
    Write-Host "Removed $InstallDir"
}

# Remove config folder unless -KeepConfig
if (-not $KeepConfig -and (Test-Path $DataDir)) {
    Remove-Item -Path $DataDir -Recurse -Force
    Write-Host "Removed $DataDir"
}
elseif ($KeepConfig) {
    Write-Host "Kept config at $DataDir"
}

Write-Host ''
Write-Host 'Uninstall complete.' -ForegroundColor Green
