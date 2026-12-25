$ErrorActionPreference = 'Stop'

$Root = $PSScriptRoot
$Csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'

if (-not (Test-Path $Csc)) {
    throw "Built-in .NET Framework C# compiler not found at: $Csc"
}

$DistDir = Join-Path $Root 'dist\VidyasagarEyeCare'
if (Test-Path $DistDir) {
    Remove-Item -Path $DistDir -Recurse -Force
}
New-Item -ItemType Directory -Path $DistDir -Force | Out-Null

$ExeOut = Join-Path $DistDir 'VsaEyeCare.exe'
$Manifest = Join-Path $Root 'src\app.manifest'
$Sources = Get-ChildItem -Path (Join-Path $Root 'src') -Filter '*.cs' | Sort-Object Name | ForEach-Object { $_.FullName }

Write-Host "Compiling $($Sources.Count) C# source files..." -ForegroundColor Cyan
& $Csc `
    /nologo `
    /target:winexe `
    /platform:anycpu `
    /optimize+ `
    /win32manifest:$Manifest `
    /out:$ExeOut `
    /r:System.dll `
    /r:System.Drawing.dll `
    /r:System.Windows.Forms.dll `
    $Sources

if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

# Copy deployment scripts, example config, and README into single USB-ready folder
Copy-Item -Path (Join-Path $Root 'scripts\Install.bat') -Destination $DistDir -Force
Copy-Item -Path (Join-Path $Root 'scripts\install.ps1') -Destination $DistDir -Force
Copy-Item -Path (Join-Path $Root 'scripts\Uninstall.bat') -Destination $DistDir -Force
Copy-Item -Path (Join-Path $Root 'scripts\uninstall.ps1') -Destination $DistDir -Force
Copy-Item -Path (Join-Path $Root 'config.example.ini') -Destination $DistDir -Force
Copy-Item -Path (Join-Path $Root 'README.md') -Destination $DistDir -Force

$ExeSizeKb = [math]::Round((Get-Item $ExeOut).Length / 1KB, 1)
Write-Host ""
Write-Host "Build complete!" -ForegroundColor Green
Write-Host "  Executable : $ExeOut ($ExeSizeKb KB)"
Write-Host "  USB Folder : $DistDir"
