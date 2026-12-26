param([string]$Server="localhost\HSK",[string]$Database="HucDoc",[switch]$TrustLocalCertificate,[Parameter(Mandatory=$true)][string]$ProgramDirectory)
$ErrorActionPreference="Stop"
if($Server -notmatch '^(localhost|\.)(\\|$)'){throw "Install the worker on the SQL Server host. Use its local instance name."}
if($Database -notmatch '^[A-Za-z0-9_]{1,120}$'){throw "Database name is not supported."}
if($Server -notmatch '^(localhost|\.)(\\[A-Za-z0-9_]+)?$'){throw "Instance name is not supported."}
$ProgramDirectory=[IO.Path]::GetFullPath($ProgramDirectory)
if(-not (Test-Path -LiteralPath (Join-Path $ProgramDirectory "HucDoc.exe") -PathType Leaf) -or $ProgramDirectory.Contains('"')){throw "Use the actual installed HucDoc application folder."}
# Keep a durable copy outside the extracted source folder.
$root=Join-Path $env:LOCALAPPDATA "HucDocBackupWorker"
New-Item -ItemType Directory -Force -Path $root | Out-Null
$worker=Join-Path $root "BackupWorker.ps1"
Copy-Item (Join-Path $PSScriptRoot "BackupWorker.ps1") $worker -Force
$opts='-NoProfile -File "'+$worker+'" -Server "'+$Server+'" -Database "'+$Database+'"'
$opts+=' -ProgramDirectory "'+$ProgramDirectory.TrimEnd('\')+'"'
if($TrustLocalCertificate){$opts+=' -TrustLocalCertificate'}
$action=New-ScheduledTaskAction -Execute "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe" -Argument $opts
$trigger=New-ScheduledTaskTrigger -Once -At (Get-Date).AddMinutes(1) -RepetitionInterval (New-TimeSpan -Minutes 5) -RepetitionDuration (New-TimeSpan -Days 3650)
$principal=New-ScheduledTaskPrincipal -UserId ([Security.Principal.WindowsIdentity]::GetCurrent().Name) -LogonType S4U -RunLevel Limited
$settings=New-ScheduledTaskSettingsSet -MultipleInstances IgnoreNew -StartWhenAvailable
Register-ScheduledTask -TaskName ("HucDoc_DailyBackup_"+$Database) -Action $action -Trigger $trigger -Principal $principal -Settings $settings -Force
Write-Host "Task installed. Configure the time and directory from HucDoc. Run a test and verify BackupHistory."
