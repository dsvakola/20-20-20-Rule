param(
    [string]$ConfigFile = '',
    [switch]$NoStart
)

$ErrorActionPreference = 'Stop'

# Ensure running elevated
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = New-Object Security.Principal.WindowsPrincipal($identity)
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Please run Install.bat (or run PowerShell as Administrator).'
}

$ScriptDir = $PSScriptRoot
$SourceExe = Join-Path $ScriptDir 'VsaEyeCare.exe'
if (-not (Test-Path $SourceExe)) {
    throw "VsaEyeCare.exe not found next to install.ps1 ($SourceExe)."
}

$InstallDir = 'C:\Program Files\VidyasagarEyeCare'
$DataDir = Join-Path $env:ProgramData 'VidyasagarEyeCare'
$TargetExe = Join-Path $InstallDir 'VsaEyeCare.exe'
$TargetCfg = Join-Path $DataDir 'config.ini'
$TaskName = 'VidyasagarEyeCare'

Write-Host '=== Vidyasagar EyeCare Installer ===' -ForegroundColor Cyan

# Unblock files copied from USB/internet
Get-ChildItem -Path $ScriptDir -File | Unblock-File -ErrorAction SilentlyContinue

# Stop any running instance
Get-Process -Name 'VsaEyeCare' -ErrorAction SilentlyContinue | ForEach-Object {
    Write-Host "Stopping running process (PID $($_.Id))..."
    Stop-Process -Id $_.Id -Force -ErrorAction SilentlyContinue
}
Start-Sleep -Milliseconds 300

# Create install folder and copy binary
New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null
Copy-Item -Path $SourceExe -Destination $TargetExe -Force

# Optional config.ini (not required — built-in defaults run 20m / 30s warning / 60s lock)
$LocalUsbCfg = Join-Path $ScriptDir 'config.ini'
$CopiedCfg = $false
if ($ConfigFile -ne '' -and (Test-Path $ConfigFile)) {
    New-Item -ItemType Directory -Path $DataDir -Force | Out-Null
    Copy-Item -Path $ConfigFile -Destination $TargetCfg -Force
    $CopiedCfg = $true
}
elseif (Test-Path $LocalUsbCfg) {
    New-Item -ItemType Directory -Path $DataDir -Force | Out-Null
    Copy-Item -Path $LocalUsbCfg -Destination $TargetCfg -Force
    $CopiedCfg = $true
}

# Restrict write access so standard student accounts cannot delete the exe
# SIDs: S-1-5-18 = SYSTEM, S-1-5-32-544 = Administrators, S-1-5-32-545 = Users
& icacls.exe $InstallDir /inheritance:r /grant:r "*S-1-5-18:(OI)(CI)F" "*S-1-5-32-544:(OI)(CI)F" "*S-1-5-32-545:(OI)(CI)RX" | Out-Null
if (Test-Path $DataDir) {
    & icacls.exe $DataDir /inheritance:r /grant:r "*S-1-5-18:(OI)(CI)F" "*S-1-5-32-544:(OI)(CI)F" "*S-1-5-32-545:(OI)(CI)RX" | Out-Null
}

# Register logon Scheduled Task for ALL users (standard + Admin, zero UAC prompt, no 72h kill limit)
$TaskXml = @"
<?xml version="1.0" encoding="UTF-16"?>
<Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
  <RegistrationInfo>
    <Description>Vidyasagar Academy 20-20-20 eye-care break utility for all user logins.</Description>
  </RegistrationInfo>
  <Triggers>
    <LogonTrigger>
      <Enabled>true</Enabled>
    </LogonTrigger>
  </Triggers>
  <Principals>
    <Principal id="Users">
      <GroupId>S-1-5-32-545</GroupId>
      <RunLevel>HighestAvailable</RunLevel>
    </Principal>
  </Principals>
  <Settings>
    <MultipleInstancesPolicy>Parallel</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <AllowHardTerminate>true</AllowHardTerminate>
    <StartWhenAvailable>false</StartWhenAvailable>
    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
    <IdleSettings>
      <StopOnIdleEnd>false</StopOnIdleEnd>
      <RestartOnIdle>false</RestartOnIdle>
    </IdleSettings>
    <AllowStartOnDemand>true</AllowStartOnDemand>
    <Enabled>true</Enabled>
    <Hidden>false</Hidden>
    <RunOnlyIfIdle>false</RunOnlyIfIdle>
    <WakeToRun>false</WakeToRun>
    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
    <Priority>7</Priority>
  </Settings>
  <Actions Context="Users">
    <Exec>
      <Command>$TargetExe</Command>
    </Exec>
  </Actions>
</Task>
"@

$TempXml = Join-Path $env:TEMP ('VsaEyeCare_Task_' + [Guid]::NewGuid().ToString('N') + '.xml')
try {
    [System.IO.File]::WriteAllText($TempXml, $TaskXml, [System.Text.Encoding]::Unicode)
    & schtasks.exe /Create /TN $TaskName /XML $TempXml /F | Out-Null
    if ($LASTEXITCODE -ne 0) {
        throw "schtasks failed with exit code $LASTEXITCODE"
    }
}
finally {
    if (Test-Path $TempXml) {
        Remove-Item $TempXml -Force -ErrorAction SilentlyContinue
    }
}

if (-not $NoStart) {
    Start-Process -FilePath $TargetExe
}

Write-Host ''
Write-Host 'Installed and running!' -ForegroundColor Green
Write-Host "  Program    : $TargetExe"
Write-Host "  Settings   : $(if ($CopiedCfg) { $TargetCfg } else { 'Built-in defaults (20 min work, 30s warning, 60s lock)' })"
Write-Host "  Auto-start : Every login (Admin and standard users)"
Write-Host '  Emergency  : Ctrl+Alt+Shift+E ends an active break early'
