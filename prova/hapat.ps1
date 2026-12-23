# Hapat e provës (thirret nga studio_ui.ps1)
Say "Windows: $([Environment]::OSVersion.VersionString) · gjuha $((Get-Culture).Name) · PowerShell $($PSVersionTable.PSVersion) · $([Inp]::Screen(1920, 1080))"
Start-Sleep 2
Say "ekrani: $([System.Windows.Forms.SystemInformation]::VirtualScreen.Size)"

Step 'instalimi me komandat e dhëna' {
  # fjalë për fjalë komandat që iu dhanë Urimit
  $z = "$env:TEMP\VaekuStudio.zip"
  Invoke-WebRequest https://github.com/tatinoka92-prog/VaekuCad/releases/download/latest/VaekuStudio.zip -OutFile $z -UseBasicParsing
  Expand-Archive $z $env:LOCALAPPDATA -Force
  $exe = "$env:LOCALAPPDATA\VaekuStudio\VaekuStudio.exe"
  $l = (New-Object -ComObject WScript.Shell).CreateShortcut([Environment]::GetFolderPath('Desktop') + "\Vaeku Studio.lnk")
  $l.TargetPath = $exe
  $l.Save()
  & $exe
  $script:p = Until { Get-Process VaekuStudio -ErrorAction SilentlyContinue | Select-Object -First 1 } 20 'procesi VaekuStudio'
  [void](Win '^Vaeku Studio$' 40)
  "zip $([math]::Round((Get-Item $z).Length / 1MB, 1)) MB"
}
Step 'mbyllja dhe hapja nga ikona në desktop' {
  CloseWin (Win '^Vaeku Studio$'); [void]$script:p.WaitForExit(10000)
  if (-not $script:p.HasExited) { throw 'programi nuk u mbyll' }
  $script:p = $null
  Invoke-Item ([Environment]::GetFolderPath('Desktop') + '\Vaeku Studio.lnk')
  $script:p = Until { Get-Process VaekuStudio -ErrorAction SilentlyContinue | Select-Object -First 1 } 20 'procesi VaekuStudio'
  [void](Win '^Vaeku Studio$' 40); Settle; Dump 'ballina'
}
Step 'projekti demo me 7 kate' {
  [void](Click 'Projekt demo' 'Text'); [void](Click '^Ndërtesë 7 kate' ''); Main-Status '^(Gati:|GABIM)' 120
  Settle; Dump 'demo'
}
Step 'dritarja e kolonave' {
  [void](Click '^Hap armimin$' 'Button'); [void](Win 'Armimi$' 30); Settle 90; Dump 'kolonat'
}
Step 'muret' { [void](Click '^Muret$' 'Button'); Settle 90; Dump 'muret' }
Step 'biblioteka' { Front (Win '^Vaeku Studio$'); [void](Click '^Biblioteka e armimit$' 'Text'); Settle 60; Dump 'biblioteka' }
Step 'rregullat' { Front (Win '^Vaeku Studio$'); [void](Click '^Rregullat konstruktive$' 'Text'); Settle 60; Dump 'rregullat' }
