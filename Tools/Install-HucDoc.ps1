param([switch]$Uninstall)
$ErrorActionPreference='Stop'
$dest=Join-Path $env:LOCALAPPDATA 'HucDocApp'
$shortcut=Join-Path ([Environment]::GetFolderPath('Desktop')) 'HucDoc.lnk'
if($Uninstall){if(Test-Path $shortcut){Remove-Item $shortcut};if(Test-Path $dest){Remove-Item $dest -Recurse -Force};Write-Host 'Application removed. SQL database and connection configuration were retained.';return}
$source=Join-Path (Split-Path $PSScriptRoot -Parent) 'Publish\win-x64'
if(!(Test-Path (Join-Path $source 'HucDoc.exe'))){throw 'First run Publish-Windows-x64.cmd on the developer PC.'}
New-Item -ItemType Directory -Force $dest|Out-Null
Copy-Item (Join-Path $source '*') $dest -Recurse -Force
$shell=New-Object -ComObject WScript.Shell
$link=$shell.CreateShortcut($shortcut);$link.TargetPath=Join-Path $dest 'HucDoc.exe';$link.WorkingDirectory=$dest;$link.Save()
Write-Host "Installed $dest"
