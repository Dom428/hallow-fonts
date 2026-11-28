# Hallow Fonts uninstaller (run from Windows Settings > Apps, or directly).
# Removes the app only. Fonts you installed with it STAY installed (they're ordinary per-user Windows fonts) - remove them in the app
# first if you want them gone. Your favourites and collections are kept only if you say so.
$dest = Join-Path $env:LOCALAPPDATA 'Programs\Hallow Fonts'
Add-Type -AssemblyName System.Windows.Forms
$keep = [System.Windows.Forms.MessageBox]::Show("Uninstall Hallow Fonts?`n`nFonts you installed stay installed.`n`nKeep your favourites, collections and settings in case you reinstall?", 'Uninstall Hallow Fonts', 'YesNoCancel', 'Question')
if ($keep -eq 'Cancel') { return }
$exe = Join-Path $dest 'HallowFonts.exe'
if ((Get-Process HallowFonts -ErrorAction SilentlyContinue) -and (Test-Path $exe)) { & $exe --cmd quit | Out-Null; Start-Sleep -Seconds 2 }
Get-Process HallowFonts -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe } | Stop-Process -Force
Start-Sleep -Milliseconds 600
foreach ($dir in [Environment]::GetFolderPath('Programs'), [Environment]::GetFolderPath('Desktop')) { Remove-Item (Join-Path $dir 'Hallow Fonts.lnk') -ErrorAction SilentlyContinue }
Remove-Item 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\HallowFonts' -Recurse -ErrorAction SilentlyContinue
if ($keep -eq 'No') {
    Remove-Item (Join-Path $env:APPDATA 'HallowFonts') -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item (Join-Path $env:LOCALAPPDATA 'HallowFonts') -Recurse -Force -ErrorAction SilentlyContinue
}
# the folder holds this script, so remove it a moment after we exit
Start-Process cmd.exe -ArgumentList "/c timeout /t 2 /nobreak >nul & rmdir /s /q `"$dest`"" -WindowStyle Hidden
[System.Windows.Forms.MessageBox]::Show('Hallow Fonts is uninstalled. Fonts you installed with it are still installed.', 'Hallow Fonts') | Out-Null
