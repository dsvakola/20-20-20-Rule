param(
    [string]$ConfigFile = '',
    [string]$Pin = '',
    [int]$WorkMinutes = 20,
    [int]$BreakSeconds = 60,
    [int]$WarningSeconds = 30,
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

# Create folders and copy binary
New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null
New-Item -ItemType Directory -Path $DataDir -Force | Out-Null
Copy-Item -Path $SourceExe -Destination $TargetExe -Force

# Determine config source
$LocalUsbCfg = Join-Path $ScriptDir 'config.ini'
$UsedConfigSource = ''

if ($ConfigFile -ne '') {
    if (-not (Test-Path $ConfigFile)) {
        throw "Specified -ConfigFile not found: $ConfigFile"
    }
    Copy-Item -Path $ConfigFile -Destination $TargetCfg -Force
    $UsedConfigSource = $ConfigFile
}
elseif ((Test-Path $LocalUsbCfg) -and ($Pin -eq '')) {
    $ans = Read-Host "Found config.ini next to Install.bat. Use it for this PC? [Y/n]"
    if ($ans -eq '' -or $ans -match '^[Yy]') {
        Copy-Item -Path $LocalUsbCfg -Destination $TargetCfg -Force
        $UsedConfigSource = $LocalUsbCfg
    }
}
elseif ((Test-Path $TargetCfg) -and ($Pin -eq '')) {
    $ans = Read-Host "Existing config found at $TargetCfg. Keep existing settings & PIN? [Y/n]"
    if ($ans -eq '' -or $ans -match '^[Yy]') {
        $UsedConfigSource = 'existing'
    }
}

if ($UsedConfigSource -eq '') {
    $PlainPin = $Pin
    if ($PlainPin -eq '') {
        while ($true) {
            $s1 = Read-Host 'Create Instructor PIN (min 4 characters)' -AsSecureString
            $s2 = Read-Host 'Confirm Instructor PIN' -AsSecureString
            $b1 = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($s1)
            $b2 = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($s2)
            try {
                $p1 = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($b1)
                $p2 = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($b2)
            }
            finally {
                [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($b1)
                [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($b2)
            }
            if ($p1.Length -lt 4) {
                Write-Host 'PIN must be at least 4 characters. Please try again.' -ForegroundColor Yellow
                continue
            }
            if ($p1 -ne $p2) {
                Write-Host 'PIN entries did not match. Please try again.' -ForegroundColor Yellow
                continue
            }
            $PlainPin = $p1
            break
        }
    }

    if ($WorkMinutes -lt 1) { $WorkMinutes = 1 }
    if ($WorkMinutes -gt 120) { $WorkMinutes = 120 }
    if ($BreakSeconds -lt 10) { $BreakSeconds = 10 }
    if ($BreakSeconds -gt 600) { $BreakSeconds = 600 }
    if ($WarningSeconds -lt 0) { $WarningSeconds = 0 }
    if ($WarningSeconds -gt 300) { $WarningSeconds = 300 }

    $SaltBytes = New-Object byte[] 16
    $Rng = New-Object System.Security.Cryptography.RNGCryptoServiceProvider
    try {
        $Rng.GetBytes($SaltBytes)
    }
    finally {
        $Rng.Dispose()
    }

    $Iterations = 100000
    $PinBytes = [System.Text.Encoding]::UTF8.GetBytes($PlainPin)
    $Kdf = New-Object System.Security.Cryptography.Rfc2898DeriveBytes($PinBytes, $SaltBytes, $Iterations)
    try {
        $HashBytes = $Kdf.GetBytes(32)
    }
    finally {
        $Kdf.Dispose()
    }

    $SaltB64 = [Convert]::ToBase64String($SaltBytes)
    $HashB64 = [Convert]::ToBase64String($HashBytes)

    $IniContent = @"
# Vidyasagar EyeCare Configuration
# Edit via Install.bat or Instructor Settings (Administrator required).

org_name=Vidyasagar Academy
break_title=Time to Rest Your Eyes
break_message=Look at something far away (20+ feet) and blink slowly.
work_minutes=$WorkMinutes
warning_seconds=$WarningSeconds
break_seconds=$BreakSeconds
idle_pause_seconds=180
idle_reset_seconds=300
play_sound=false
hotkey=Ctrl+Alt+Shift+E

# Instructor PIN hash (PBKDF2-SHA1). Never store plaintext PIN here.
pin_salt=$SaltB64
pin_hash=$HashB64
pin_iterations=$Iterations
"@

    $Utf8NoBom = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllText($TargetCfg, $IniContent, $Utf8NoBom)
    $UsedConfigSource = 'generated'
}

# Restrict write access so standard student accounts cannot alter config or delete the exe
# SIDs: S-1-5-18 = SYSTEM, S-1-5-32-544 = Administrators, S-1-5-32-545 = Users
& icacls.exe $InstallDir /inheritance:r /grant:r "*S-1-5-18:(OI)(CI)F" "*S-1-5-32-544:(OI)(CI)F" "*S-1-5-32-545:(OI)(CI)RX" | Out-Null
& icacls.exe $DataDir /inheritance:r /grant:r "*S-1-5-18:(OI)(CI)F" "*S-1-5-32-544:(OI)(CI)F" "*S-1-5-32-545:(OI)(CI)RX" | Out-Null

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
Write-Host 'Installation complete!' -ForegroundColor Green
Write-Host "  Program       : $TargetExe"
Write-Host "  Config        : $TargetCfg (source: $UsedConfigSource)"
Write-Host "  Auto-start    : Scheduled Task '\$TaskName' (All users, Admin & standard)"
Write-Host '  Hotkey        : Ctrl+Alt+Shift+E (or double-click tray icon)'
Write-Host ''
Write-Host 'Tip for deploying to remaining lab PCs:' -ForegroundColor Yellow
Write-Host "  Copy $TargetCfg into your USB folder next to Install.bat"
Write-Host '  so every PC reuses the exact same settings and hashed PIN.'
