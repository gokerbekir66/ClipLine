# ClipLine (by GKR Studio) one-line installer for Windows. In PowerShell:
#   irm https://github.com/gokerbekir66/ClipLine/releases/latest/download/install-windows.ps1 | iex
# Installs (or updates) ClipLine in %LOCALAPPDATA%\Programs\ClipLine, adds a Start menu shortcut and starts it.
# No admin rights needed.

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'   # much faster downloads in Windows PowerShell 5.1
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

$url  = 'https://github.com/gokerbekir66/ClipLine/releases/latest/download/ClipLine-win-x64.zip'
$dest = Join-Path $env:LOCALAPPDATA 'Programs\ClipLine'
$tmp  = Join-Path $env:TEMP ('clipline-install-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tmp | Out-Null
try {
    Write-Host 'Downloading ClipLine...'
    Invoke-WebRequest -Uri $url -OutFile (Join-Path $tmp 'ClipLine.zip') -UseBasicParsing
    Write-Host 'Extracting...'
    Expand-Archive -Path (Join-Path $tmp 'ClipLine.zip') -DestinationPath (Join-Path $tmp 'x') -Force

    # close a running copy, then copy the new files over
    $running = @(Get-Process -Name 'ClipLine' -ErrorAction SilentlyContinue)
    $running | Stop-Process -Force -ErrorAction SilentlyContinue
    $running | ForEach-Object { try { $_.WaitForExit(10000) | Out-Null } catch {} }
    Start-Sleep -Milliseconds 500
    New-Item -ItemType Directory -Force -Path $dest | Out-Null
    Copy-Item -Path (Join-Path $tmp 'x\*') -Destination $dest -Recurse -Force
    Get-ChildItem -Path $dest -Recurse -File | Unblock-File

    $exe = Join-Path $dest 'ClipLine.exe'
    $lnk = Join-Path ([Environment]::GetFolderPath('Programs')) 'ClipLine.lnk'
    $shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($lnk)
    $shortcut.TargetPath = $exe
    $shortcut.WorkingDirectory = $dest
    $shortcut.Description = 'ClipLine'
    $shortcut.Save()

    Write-Host "ClipLine is installed in $dest (Start menu: ClipLine). Starting..."
    Start-Process -FilePath $exe
}
finally {
    Remove-Item -Path $tmp -Recurse -Force -ErrorAction SilentlyContinue
}
