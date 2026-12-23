# Vaeku Studio: instalimi dhe perditesimi. Ne PowerShell:
#   irm https://raw.githubusercontent.com/tatinoka92-prog/VaekuCad/main/studio.ps1 | iex
& {
  $ErrorActionPreference = 'Stop'; $ProgressPreference = 'SilentlyContinue'   # shiriti i PowerShell-it e ngadaleson shume shkarkimin
  $dir = "$env:LOCALAPPDATA\VaekuStudio"; $exe = "$dir\VaekuStudio.exe"; $zip = "$env:TEMP\VaekuStudio.zip"
  while (Get-Process VaekuStudio -ErrorAction SilentlyContinue) { [void](Read-Host 'Vaeku Studio eshte i hapur. Mbylle dhe shtyp Enter') }
  Write-Host 'Duke shkarkuar Vaeku Studio (rreth 70 MB)...'
  [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
  Invoke-WebRequest 'https://github.com/tatinoka92-prog/VaekuCad/releases/download/latest/VaekuStudio.zip' -OutFile $zip -UseBasicParsing
  Expand-Archive $zip $env:LOCALAPPDATA -Force
  Remove-Item $zip
  $sh = New-Object -ComObject WScript.Shell
  foreach ($d in [Environment]::GetFolderPath('Desktop'), [Environment]::GetFolderPath('Programs')) {
    $l = $sh.CreateShortcut("$d\Vaeku Studio.lnk"); $l.TargetPath = $exe; $l.Save()
  }
  Write-Host 'Gati. Ikona "Vaeku Studio" eshte ne desktop.'
  Start-Process $exe
}
