# VAEKU struct: instalimi dhe perditesimi. Ne PowerShell:
#   irm https://raw.githubusercontent.com/tatinoka92-prog/VaekuCad/main/studio.ps1 | iex
& {
  $ErrorActionPreference = 'Stop'; $ProgressPreference = 'SilentlyContinue'   # shiriti i PowerShell-it e ngadaleson shume shkarkimin
  $dir = "$env:LOCALAPPDATA\VaekuStudio"; $exe = "$dir\VaekuStudio.exe"; $zip = "$env:TEMP\VaekuStudio.zip"
  while (Get-Process VaekuStudio -ErrorAction SilentlyContinue) { [void](Read-Host 'VAEKU struct eshte i hapur. Mbylle dhe shtyp Enter') }
  Write-Host 'Duke shkarkuar VAEKU struct (rreth 70 MB)...'
  [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
  # GitHub ndonjehere pergjigjet 503 per pak sekonda: provohet perseri para se te dale gabimi
  for ($i = 1; ; $i++) {
    try { Invoke-WebRequest 'https://github.com/tatinoka92-prog/VaekuCad/releases/download/latest/VaekuStudio.zip' -OutFile $zip -UseBasicParsing; break }
    catch { if ($i -ge 4) { throw }; Write-Host "Shkarkimi nuk shkoi ($($_.Exception.Message)). Po e provoj perseri..."; Start-Sleep (5 * $i) }
  }
  Expand-Archive $zip $env:LOCALAPPDATA -Force
  Remove-Item $zip
  $sh = New-Object -ComObject WScript.Shell
  foreach ($d in [Environment]::GetFolderPath('Desktop'), [Environment]::GetFolderPath('Programs')) {
    $l = $sh.CreateShortcut("$d\VAEKU struct.lnk"); $l.TargetPath = $exe; $l.Save()
    # emri i meparshem i programit: ikona e vjeter hiqet, qe te mos mbeten dy
    if (Test-Path "$d\Vaeku Studio.lnk") { Remove-Item "$d\Vaeku Studio.lnk" }
  }
  # skedaret e projektit (.vaeku) hapen me dyklikim; vetem per kete perdorues
  $k = 'HKCU:\Software\Classes'; $v = [ordered]@{ '.vaeku' = 'VaekuStudio.Projekt'; 'VaekuStudio.Projekt' = 'Projekt i VAEKU struct'
    'VaekuStudio.Projekt\DefaultIcon' = "`"$exe`",0"; 'VaekuStudio.Projekt\shell\open\command' = "`"$exe`" `"%1`"" }
  foreach ($n in $v.Keys) { [void](New-Item "$k\$n" -Force); Set-Item "$k\$n" $v[$n] }
  Write-Host 'Gati. Ikona "VAEKU struct" eshte ne desktop.'
  Start-Process $exe
}
