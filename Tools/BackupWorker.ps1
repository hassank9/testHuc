param([string]$Server="localhost\HSK",[string]$Database="HucDoc",[switch]$TrustLocalCertificate,[string]$ProgramDirectory="")
$ErrorActionPreference="Stop"
if($TrustLocalCertificate -and $Server -notmatch '^(localhost|\.)(\\|$)'){throw "TrustLocalCertificate is allowed only for the local server."}
$builder=New-Object System.Data.SqlClient.SqlConnectionStringBuilder
$builder.DataSource=$Server; $builder.InitialCatalog=$Database; $builder.IntegratedSecurity=$true
$builder.Encrypt=$true; $builder.TrustServerCertificate=[bool]$TrustLocalCertificate; $builder.ConnectTimeout=10
$c=New-Object System.Data.SqlClient.SqlConnection($builder.ConnectionString)
function Scalar($sql){$cmd=$c.CreateCommand();$cmd.CommandText=$sql;try{return $cmd.ExecuteScalar()}finally{$cmd.Dispose()}}
function Exec($sql,$argsMap){$cmd=$c.CreateCommand();$cmd.CommandText=$sql;$cmd.CommandTimeout=0;foreach($key in $argsMap.Keys){[void]$cmd.Parameters.AddWithValue($key,$argsMap[$key])};try{[void]$cmd.ExecuteNonQuery()}finally{$cmd.Dispose()}}
$c.Open()
try{
  $locked=Scalar "DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource=N'HucDocScheduledBackup',@LockMode=N'Exclusive',@LockOwner=N'Session',@LockTimeout=0;SELECT @r"
  if($locked -lt 0){return}
  $enabled=Scalar "SELECT ValueText FROM dbo.Settings WHERE KeyName=N'BackupEnabled'"
  if($enabled -ne 'true'){return}
  $now=Get-Date
  $last=Scalar "SELECT ValueText FROM dbo.Settings WHERE KeyName=N'BackupLastDate'"
  if($last -eq $now.ToString('yyyy-MM-dd')){return}
  $schedule=[TimeSpan]::ParseExact((Scalar "SELECT ValueText FROM dbo.Settings WHERE KeyName=N'BackupTime'"),'hh\:mm',[Globalization.CultureInfo]::InvariantCulture)
  if($now.TimeOfDay -lt $schedule){return}
  $directory=Scalar "SELECT ValueText FROM dbo.Settings WHERE KeyName=N'BackupDirectory'"
  if([string]::IsNullOrWhiteSpace($directory)){throw "Backup directory is empty"}
  $path=Join-Path $directory ('HucDoc_Auto_'+$now.ToString('yyyyMMdd_HHmmssfff')+'.bak')
  if([string]::IsNullOrWhiteSpace($ProgramDirectory) -or -not (Test-Path -LiteralPath (Join-Path $ProgramDirectory "HucDoc.exe") -PathType Leaf)){throw "Install the scheduled worker again with -ProgramDirectory pointing to the installed HucDoc application."}
  $program=[IO.Path]::GetFullPath($ProgramDirectory).TrimEnd('\')+'\'
  $bundle=[IO.Path]::ChangeExtension($path,".zip")
  if([IO.Path]::GetFullPath($bundle).StartsWith($program,[StringComparison]::OrdinalIgnoreCase)){throw "Backup folder must be outside the application folder."}
  $db='['+$Database.Replace(']',']]')+']'
  try{
    Exec ("BACKUP DATABASE "+$db+" TO DISK=@p WITH COPY_ONLY,CHECKSUM") @{'@p'=$path}
    Exec "RESTORE VERIFYONLY FROM DISK=@p WITH CHECKSUM" @{'@p'=$path}
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $temp=$bundle+".partial"
    $zip=[IO.Compression.ZipFile]::Open($temp,[IO.Compression.ZipArchiveMode]::Create)
    try{
      $manifest=@{}
      function AddBackupFile($file,$name){
        $manifest[$name]=(Get-FileHash -Algorithm SHA256 -LiteralPath $file).Hash
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$file,$name,[IO.Compression.CompressionLevel]::Optimal)
      }
      AddBackupFile $path "database/HucDoc.bak"
      Get-ChildItem -LiteralPath $program -File -Recurse | Where-Object { -not ($_.Attributes -band [IO.FileAttributes]::ReparsePoint) -and $_.Extension -notin '.bak','.zip','.tmp','.log','.pdb' } | ForEach-Object { AddBackupFile $_.FullName ("application/"+$_.FullName.Substring($program.Length).Replace('\','/')) }
      $settings=Join-Path $env:LOCALAPPDATA 'HucDoc\connection.json'
      if(Test-Path -LiteralPath $settings){AddBackupFile $settings "settings/connection.json"}
      $entry=$zip.CreateEntry("manifest.json");$writer=New-Object IO.StreamWriter($entry.Open())
      try{$writer.Write((@{Version="6.5";CreatedAt=$now.ToString("o");Database=$Database;Files=$manifest}|ConvertTo-Json -Depth 4))}finally{$writer.Dispose()}
    }finally{$zip.Dispose()}
    $check=[IO.Compression.ZipFile]::OpenRead($temp)
    try{
      if(-not $manifest.ContainsKey("application/HucDoc.exe")){throw "Application missing"}
      $sha=[Security.Cryptography.SHA256]::Create()
      try{foreach($name in $manifest.Keys){$entry=$check.GetEntry($name);if($null -eq $entry){throw "Missing $name"};$stream=$entry.Open();try{$hash=[BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','');if($hash -ne $manifest[$name]){throw "Hash mismatch: $name"}}finally{$stream.Dispose()}}}finally{$sha.Dispose()}
    }finally{$check.Dispose()}
    [IO.File]::Move($temp,$bundle)
    Exec "INSERT dbo.BackupHistory(PathName,Success,Message) VALUES(@p,1,N'Scheduled full ZIP verified')" @{'@p'=$bundle}
    Exec "UPDATE dbo.Settings SET ValueText=@v WHERE KeyName=N'BackupLastDate'" @{'@v'=$now.ToString('yyyy-MM-dd')}
    Exec "INSERT dbo.AuditLog(UserId,ActionName,Details) VALUES(NULL,N'Scheduled backup',@p)" @{'@p'=$path}
  }catch{
    if($temp -and (Test-Path -LiteralPath $temp)){Remove-Item -LiteralPath $temp -Force}
    $message=$_.Exception.Message
    if($message.Length -gt 1000){$message=$message.Substring(0,1000)}
    Exec "INSERT dbo.BackupHistory(PathName,Success,Message) VALUES(@p,0,@m)" @{'@p'=$path;'@m'=$message}
    throw
  }
}finally{$c.Close();$c.Dispose()}
