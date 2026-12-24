# Hapat e provës (thirret nga studio_ui.ps1)
Say "Windows: $([Environment]::OSVersion.VersionString) · gjuha $((Get-Culture).Name) · PowerShell $($PSVersionTable.PSVersion) · $([Inp]::Screen(1920, 1080))"
Start-Sleep 2
Say "ekrani: $([System.Windows.Forms.SystemInformation]::VirtualScreen.Size)"

Step 'instalimi' {
  if ($script:only -eq 'mjetet') {
    # komandat e para që iu dhanë Urimit, fjalë për fjalë: duhet të punojnë ende
    $z = "$env:TEMP\VaekuStudio.zip"
    Invoke-WebRequest https://github.com/tatinoka92-prog/VaekuCad/releases/download/latest/VaekuStudio.zip -OutFile $z -UseBasicParsing
    Expand-Archive $z $env:LOCALAPPDATA -Force
    $exe = "$env:LOCALAPPDATA\VaekuStudio\VaekuStudio.exe"
    $l = (New-Object -ComObject WScript.Shell).CreateShortcut([Environment]::GetFolderPath('Desktop') + "\Vaeku Studio.lnk")
    $l.TargetPath = $exe
    $l.Save()
    & $exe
  }
  else { irm https://raw.githubusercontent.com/tatinoka92-prog/VaekuCad/main/studio.ps1 | iex }   # rreshti i vetëm te README
  $script:p = Until { Get-Process VaekuStudio -ErrorAction SilentlyContinue | Select-Object -First 1 } 20 'procesi VaekuStudio'
  [void](Win '^Vaeku Studio$' 40)
  "$(@(Get-ChildItem "$env:LOCALAPPDATA\VaekuStudio" -Recurse -File).Count) skedarë, $([int]((Get-ChildItem "$env:LOCALAPPDATA\VaekuStudio" -Recurse -File | Measure-Object Length -Sum).Sum / 1MB)) MB"
}
if (Pjesa 'kolonat') {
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
  (Get-One '^K\d+ – ' 'Text').Name
}

}
# --------------------------------------------------------------- ndihmës për dritaren e armimit
function Arm { Win 'Armimi$' 10 }
function Txt([string]$rx) { (Get-One $rx 'Text' 10 (Arm)).Name }
# elementi i tipit $type në rreshtin e etiketës $label, djathtas saj; $k = i sati
function AtRow([string]$label, [string]$type, [string]$name = '', [int]$k = 0, $root = $null) {
  if (-not $root) { $root = Arm }
  $l = Get-One $label 'Text' 10 $root
  $r = @(Els $name $type $root | Where-Object { [Math]::Abs($_.Y - $l.Y) -le 14 -and $_.X -gt $l.L -and $_.L -lt $l.L + 440 -and -not $_.Off } | Sort-Object L)
  if ($r.Count -le $k) { throw "te rreshti '$($l.Name)' nuk ka $type '$name'" }
  $r[$k]
}
function Val($e) { $e.El.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value }
function SetBox($e, [string]$v) { [Inp]::Click($e.X, $e.Y); Keys '^a'; Keys $v; Keys '{ENTER}'; Start-Sleep -Milliseconds 400 }
# shigjeta djathtas: te kutitë që shkruhen, klikimi në mes vetëm vendos kursorin
function Pick($combo, [string]$rx) { [Inp]::Click([int]($combo.L + $combo.W - 9), $combo.Y); Start-Sleep -Milliseconds 400; $o = @(Until { @(Els $rx '' | Where-Object { $_.Type -in 'Text', 'ListItem' -and -not $_.Off -and $_.T -ge $combo.T + $combo.H - 4 }) } 6 "zgjedhja '$rx'")[0]; [Inp]::Click($o.X, $o.Y); Start-Sleep -Milliseconds 300 }
# dialogu i papritur (MessageBox): teksti i tij; $press = butoni që shtypet
function Box([string]$press = '', [int]$sec = 5) {
  $end = (Get-Date).AddSeconds($sec)
  while ($true) {
    $k = @([Inp]::Dialog($script:p.Id) | ForEach-Object { $q = $_ -split '\|'; [pscustomobject]@{ C = $q[0]; T = $q[1]; X = [int]$q[2]; Y = [int]$q[3] } })
    if ($k.Count) {
      $t = "[$($k[0].T)] " + (@($k | Where-Object C -eq 'Static' | ForEach-Object T) -join ' ')
      if ($press) { $b = @($k | Where-Object { $_.C -eq 'Button' -and $_.T -match $press })[0]; if (-not $b) { throw "dialogu $t nuk ka butonin '$press': $(@($k | Where-Object C -eq 'Button' | ForEach-Object T) -join ', ')" }; Start-Sleep -Milliseconds 300; [Inp]::Click($b.X, $b.Y) }
      return $t
    }
    if ((Get-Date) -gt $end) { return '' }
    Start-Sleep -Milliseconds 150
  }
}
# verdikti i panelit: "✓ KALON …" ose "× NUK KALON …" (jo numëruesi "0 nuk kalon")
function Banner { Txt '^[✓×] (KALON|NUK KALON)' }
function NoBox { $t = Box '' 0; if ($t) { Keys '{ESC}'; throw "dialog i papritur: $t" } }
# blloku i fletës nën maus: kërkon me radhë pika derisa shiriti poshtë shkruan "Blloku: …"
function FindBlock([string]$rx) {
  $w = (Arm).Current.BoundingRectangle; $x0 = [int]$w.X + 560; $x1 = [int]$w.Right - 700; $y0 = [int]$w.Y + 190; $y1 = [int]$w.Bottom - 110
  $st = (Arm).FindFirst($TS::Descendants, (New-Object System.Windows.Automation.PropertyCondition($AE::AutomationIdProperty, 'gjendja')))
  for ($y = $y0; $y -lt $y1; $y += 30) { for ($x = $x0; $x -lt $x1; $x += 30) {
    [Inp]::SetCursorPos($x, $y); Start-Sleep -Milliseconds 25; $t = $st.Current.Name
    if ($t -match $rx) { [Inp]::Move($x, $y); return [pscustomobject]@{ X = $x; Y = $y; Name = ($t -replace ' – tërhiqe.*', '') } }
  } }
  throw "në fletë nuk u gjet blloku '$rx'"
}

# --------------------------------------------------------------- kolonat
if (Pjesa 'kolonat') {
Step 'kolonat: një shufër më shumë sipas b' {
  $n0 = Txt '^Gjithsej '; $b = AtRow '^Shufra sipas b' 'Button' '^\+$'; [Inp]::Click($b.X, $b.Y); Settle; NoBox
  $c = Txt '^Gjithsej '; if ($n0 -eq $c) { throw "numri nuk ndryshoi: $n0" }; "$n0 → $c"
}
Step 'kolonat: diametri 20' { Pick (AtRow '^Ø$' 'ComboBox') '^Ø20$'; Settle; NoBox; $c = Txt '^Gjithsej '; if ($c -notmatch 'Ø20') { throw $c }; $c }
Step 'kolonat: hapi me presje 12,5' {
  $e = AtRow '^Mesi$' 'Edit'; $was = Val $e; SetBox $e '12,5'; Settle; NoBox
  $v = Val (AtRow '^Mesi$' 'Edit'); if ($v -notmatch '^12[.,]5$') { throw "nga $was, pas '12,5' doli '$v'" }; "$was → $v · $(Banner)"
}
# EC2 9.5.3(3): s ≤ min(20Ø, b, 400) = 400 mm te Ø20
Step 'kolonat: hapi 45 nuk duhet të kalojë' {
  SetBox (AtRow '^Mesi$' 'Edit') '45'; Settle; NoBox; $t = Banner; if ($t -notmatch 'NUK KALON') { throw $t }
  SetBox (AtRow '^Mesi$' 'Edit') '15'; Settle; "$t → $(Banner)"
}
Step 'kolonat: këmbët e stafave' { Pick (AtRow '^Këmbët$' 'ComboBox' '' 0) '^2$'; Settle; NoBox; $t = Banner; if ($t -notmatch 'NUK KALON') { throw "2 këmbë me 3 shufra: $t" }; Pick (AtRow '^Këmbët$' 'ComboBox' '' 0) '^4$'; Settle; NoBox; "2 këmbë: $t · 4 këmbë: $(Banner)" }
Step 'kolonat: seksioni 50x70 dhe kthimi' {
  SetBox (AtRow '^Seksioni b × h' 'Edit') '50x70'; Settle; NoBox; $t = Txt '^\d+×\d+ · '; if ($t -notmatch '^50×70') { throw $t }
  [void](Click '^Kthe seksionin e modelit$' 'Button' 5); Settle; NoBox; "$t → $(Txt '^\d+×\d+ · ')"
}
Step 'kolonat: ruajtja me Ctrl+S' {
  Keys '^s'; $t = Txt '^(U ruajt|GABIM|Projekti u ringarkua)'; Settle; NoBox; if ($t -notmatch '^U ruajt') { throw $t }
  "$t · $(Txt '^Me dorë')"
}
Step 'fleta: zvarritja e një blloku me maus' {
  $b = FindBlock '^Blloku: prerja'; [Inp]::Drag($b.X, $b.Y, $b.X - 60, $b.Y + 40); Start-Sleep -Milliseconds 500; NoBox
  Txt 'zhvendosur '
}
Step 'fleta: fshirja me Delete dhe kthimi' {
  $b = FindBlock '^Blloku: vendndodhja'; [Inp]::Click($b.X, $b.Y); Start-Sleep -Milliseconds 400; Keys '{DELETE}'; $t = Txt 'u fshi nga fleta'; Shot 'fleta_pas_fshirjes'
  [void](Click 'blloqet në vendet e pluginit' 'Button' 5); Settle; NoBox; "$t"
}
Step 'fleta: zmadhimi me rrotë, Prerjet, 3D' {
  $w = (Arm).Current.BoundingRectangle; $x = [int]($w.X + 800); $y = [int]($w.Y + 400)
  [Inp]::Wheel($x, $y, 6); Start-Sleep 1; Shot 'fleta_e_zmadhuar'
  [void](Click '^Prerjet$' 'Button' 5 (Arm)); Settle; Shot 'prerjet'
  [void](Click '^3D$' 'Button' 5 (Arm)); Settle 90; NoBox; Shot 'pamja_3D'; [Inp]::Drag($x, $y, $x + 140, $y + 30); Start-Sleep 1; NoBox; Shot 'pamja_3D_e_rrotulluar'
  [void](Click '^Fleta$' 'Button' 5 (Arm)); Settle
}
Step 'fleta: shkalla e pamjes 1:75 dhe kthimi te auto' {
  $c = @(Els '' 'ComboBox' (Arm) | Where-Object { $_.T -lt (Arm).Current.BoundingRectangle.Y + 160 } | Sort-Object L)
  Pick $c[1] '^1:75'; $t = Txt '^(Zgjedhja u ruajt|GABIM)'; Settle 90; NoBox; Shot 'shkalla_75'
  $c = @(Els '' 'ComboBox' (Arm) | Where-Object { $_.T -lt (Arm).Current.BoundingRectangle.Y + 160 } | Sort-Object L)
  Pick $c[1] '^Auto'; Settle 90; NoBox; $t
}
Step 'kolonat: ruajtja te kati tjetër nuk prek THEMELI-n' {
  $b0 = Txt '^Gjithsej '; [void](Click '^KATI 3$' 'Button' 5 (Arm)); Settle; NoBox; $b3 = Txt '^Gjithsej '
  Keys '^s'; Start-Sleep -Milliseconds 500; Settle; NoBox; [void](Click '^THEMELI$' 'Button' 5 (Arm)); Settle; NoBox; $b1 = Txt '^Gjithsej '
  if ($b0 -ne $b1) { throw "THEMELI para: $b0, pas ruajtjes te KATI 3: $b1" }; "THEMELI $b1 · KATI 3 $b3"
}
Step 'kolonat: kati tjetër dhe kolona tjetër' {
  [void](Click '^KATI 3$' 'Button' 5 (Arm)); Settle; NoBox; $f3 = Txt '^KATI 3 · h'
  $k = @(Els '^K2  ' 'Text' (Arm))[0]; [Inp]::Click($k.X, $k.Y); Settle; NoBox; $t = Txt '^K\d+ – '; if ($t -notmatch '^K2') { throw $t }; "$f3 · $t"
}
Step 'kolonat: kërkimi' { $e = @(Els '' 'Edit' (Arm) | Sort-Object T)[0]; [Inp]::Click($e.X, $e.Y); Keys 'K3'; Start-Sleep 1; $n = @(Els '^K\d+  ' 'Text' (Arm)).Count; Keys '^a'; Keys '{DELETE}'; Start-Sleep 1; $m = @(Els '^K\d+  ' 'Text' (Arm)).Count; if ($n -ne 1 -or $m -lt 3) { throw "K3 → $n rreshta, pa kërkim $m" }; "1 nga $m" }
Step 'eksporti i një kolone (DWG)' {
  [void](Click '^Eksporto në CAD' 'Button' 5 (Arm)); [void](Click '^Vetëm K' 'Button' 8); [void](Click '^Eksporto…$' 'Button' 5); SaveAs "$Out\K2.dwg"
  $t = Txt '^(U ruajtën|GABIM|Asnjë|Skedari është)'; if (-not (Test-Path "$Out\K2.dwg")) { throw $t }; "$t $([int]((Get-Item "$Out\K2.dwg").Length / 1KB)) KB"
}
Step 'eksporti i tabelës (CSV)' { [void](Click '^Eksporto tabelën' 'Button' 5 (Arm)); SaveAs "$Out\kolonat.csv"; $t = Txt '^(Tabela u ruajt|GABIM)'; (Get-Content "$Out\kolonat.csv" -Encoding UTF8 | Select-Object -First 2) -join ' // ' }
Step 'AutoCAD pa AutoCAD: mesazhi' {
  [void](Click '^Design → AutoCAD' 'Button' 5 (Arm)); [void](Click '^Vizato në AutoCAD$' 'Button' 8); Txt '^(AutoCAD-i nuk|GABIM|U vizat)'
}
Step 'mbyllja me ndryshime të paruajtura' {
  $b = AtRow '^Shufra sipas h' 'Button' '^\+$'; [Inp]::Click($b.X, $b.Y); Settle
  CloseWin (Arm); $t = Box 'Cancel|Anulo' 6; if (-not $t) { throw 'nuk pyeti' }; Start-Sleep -Milliseconds 600; [void](Arm)
  CloseWin (Arm); [void](Box '^(No|Jo|&No)$' 6); Start-Sleep 1; if (@(Tops | Where-Object { $_.Current.Name -match 'Armimi$' }).Count) { throw 'dritarja nuk u mbyll' }; $t
}

}

# --------------------------------------------------------------- muret
if (Pjesa 'muret') {
Step 'muret: demo me kafaz ashensori' {
  Front (Win '^Vaeku Studio$'); [void](Click 'Projekt demo' 'Text'); [void](Click '^Kafaz ashensori' ''); $t = Main-Status '^(Gati:|GABIM)' 120; Settle
  [void](Click '^Hap armimin$' 'Button'); [void](Arm); Settle 90; if (@(Els '^MURET · ' 'Text' (Arm)).Count -eq 0) { [void](Click '^Muret$' 'Button' 5 (Arm)); Settle 90 }; NoBox; Dump 'muret'; "$t · $(Txt '^MURET')"
}
Step 'muret: ndryshimi i rrjetës dhe ruajtja' {
  $c = @(Els '' 'ComboBox' (Arm) | Where-Object { $_.L -gt (Arm).Current.BoundingRectangle.Right - 450 } | Sort-Object T)
  if (-not $c.Count) { throw 'paneli i murit nuk ka fusha zgjedhjeje' }
  [Inp]::Click($c[0].X, $c[0].Y); Start-Sleep -Milliseconds 400; Keys '{DOWN}'; Keys '{ENTER}'; Settle 90; NoBox; Shot 'muret_pas_ndryshimit'
  [void](Click '^Ruaj ndryshimet$' 'Button' 5 (Arm)); $t = Txt '^(U ruajt|GABIM)'; Settle 90; NoBox; "$t · $(Txt '^Me dorë')"
}
Step 'muret: elementi i dytë dhe 3D' {
  $l = @(Els '' 'ListItem' (Arm) | Where-Object { $_.On -and $_.L -lt (Arm).Current.BoundingRectangle.X + 100 -and -not $_.Off } | Sort-Object T); [Inp]::Click($l[1].X, $l[1].T + 14); Settle 90; NoBox; Shot 'muri_2'
  [void](Click '^3D$' 'Button' 5 (Arm)); Settle 90; NoBox; "$($l.Count) rreshta në listë"
}
Step 'muret: mbyllja' { CloseWin (Arm); NoBox }

}

# --------------------------------------------------------------- eksporti i gjithë projektit
if (Pjesa 'eksporti') {
Step 'plani i plotë: hapja' { Front (Win '^Vaeku Studio$'); [void](Click 'Projekt demo' 'Text'); [void](Click '^Plan i plotë' ''); $t = Main-Status '^(Gati:|GABIM)' 120; Settle; $t }
foreach ($x in 'DWG', 'DXF', 'PDF') {
  Step "eksporti i projektit $x" {
    Front (Win '^Vaeku Studio$'); [void](Click '^Eksporto projektin' 'Button'); [void](Click "^$x…$" ''); $f = "$Out\projekti.$($x.ToLower())"; SaveAs $f
    $t = Main-Status '^(U ruajtën|GABIM|Asnjë|Skedari është)' 180; if (-not (Test-Path $f)) { throw $t }; "$t $([math]::Round((Get-Item $f).Length / 1MB, 1)) MB"
  }
}

}

# --------------------------------------------------------------- projekt i vërtetë: hapja, ruajtja, rihapja
if ((Pjesa 'projekti') -and $Json) {
  Step 'projekti nga Revit (vk_cad.json)' {
    Front (Win '^Vaeku Studio$'); [void](Click '^Revit…$' 'Text'); $d = Win '^Eksporti nga Revit$' 15; Start-Sleep -Milliseconds 700; Paste $Json; Keys '{ENTER}'
    $t = Main-Status '^(Gati:|GABIM|Nuk gjendet)' 120; Settle; if ($t -notmatch '^Gati') { throw $t }; $t
  }
  Step 'projekti: ndryshimi i K1 dhe ruajtja në skedar' {
    [void](Click '^Hap armimin$' 'Button'); [void](Arm); Settle 90; $b = AtRow '^Shufra sipas b' 'Button' '^\+$'; [Inp]::Click($b.X, $b.Y); Settle
    $script:k1 = Txt '^Gjithsej '; [void](Click '^Ruaj ndryshimet$' 'Button' 5 (Arm)); $t = Txt '^(U ruajt|GABIM)'; Settle; NoBox
    $m = Join-Path (Split-Path $Json) 'vk_manual.json'; if (-not (Test-Path $m)) { throw "vk_manual.json nuk u krijua: $t" }; "$($script:k1) · $t"
  }
  Step 'projekti: rregulli i ri ruhet pranë tij' {
    CloseWin (Arm); Front (Win '^Vaeku Studio$'); [void](Click '^Rregullat konstruktive$' 'Text'); $r = Win 'Rregullat konstruktive$'; Settle 60
    $e = @(Els '' 'Edit' $r | Sort-Object T)[0]; [Inp]::Click($e.X, $e.Y); Keys 'RK-11'; Start-Sleep 1; [void](Click '^Hapi i stafave në mes$' 'Text' 8 $r); Start-Sleep 1; Dump 'rregulli'
    $e = @(Els '' 'Edit' $r | Where-Object { $_.L -gt $r.Current.BoundingRectangle.Right - 400 } | Sort-Object T)[0]; [Inp]::Click($e.X, $e.Y); Keys '^a'; Keys '17,5'; Start-Sleep -Milliseconds 900; Shot 'rregulli_i_ri'
    [void](Click '^Zbato te projekti$' 'Button' 5 $r); $t = (Get-One '(u zbatua|u zbatuan|dështoi)' 'Text' 60 $r).Name; NoBox; CloseWin $r; [void](Box '' 1)
    if (-not (Test-Path (Join-Path (Split-Path $Json) 'vk_rregullat.json'))) { throw "vk_rregullat.json nuk u krijua: $t" }; $t
  }
  Step 'projekti: programi mbyllet, rihapet, ndryshimet janë aty' {
    CloseWin (Win '^Vaeku Studio$'); [void](Box '' 1); [void]$script:p.WaitForExit(10000); if (-not $script:p.HasExited) { throw 'programi nuk u mbyll' }; $script:p = $null
    Invoke-Item ([Environment]::GetFolderPath('Desktop') + '\Vaeku Studio.lnk'); $script:p = Until { Get-Process VaekuStudio -ErrorAction SilentlyContinue | Select-Object -First 1 } 20 'procesi VaekuStudio'
    [void](Win '^Vaeku Studio$' 40); Settle; $q = @(Els '^Revit · ' 'Text')[0]; if (-not $q) { throw 'te "Projektet e fundit" nuk ka asgjë' }; [Inp]::Click($q.X, $q.Y)
    $t = Main-Status '^(Gati:|GABIM)' 120; Settle; [void](Click '^Hap armimin$' 'Button'); [void](Arm); Settle 90; $k = Txt '^Gjithsej '
    if ($k -ne $script:k1) { throw "para mbylljes '$($script:k1)', pas rihapjes '$k'" }; "$k · $(Txt '^Me dorë') · mesi $(Val (AtRow '^Mesi$' 'Edit')) cm"
  }
  Step 'projekti: mbyllja e dritares' { CloseWin (Arm); NoBox }
}

# --------------------------------------------------------------- MIDAS i mbyllur
if (Pjesa 'mjetet') {
Step 'MIDAS i mbyllur: mesazhi' {
  Front (Win '^Vaeku Studio$'); [void](Click '^Merr nga MIDAS-i i hapur$' 'Text'); Start-Sleep 3; Shot 'midas_dialogu'; $w = Box '' 2; if ($w) { Keys '{ESC}' }; Start-Sleep 1
  "dialogu: $(if ($w) { $w.Substring(0, [Math]::Min(90, $w.Length)) } else { 'asnjë' }) · $(Main-Status '^(Çelësi|GABIM|Te )' 30)"
}

# --------------------------------------------------------------- biblioteka
Step 'biblioteka: kërkimi, vlera, eksporti' {
  Front (Win '^Vaeku Studio$'); [void](Click '^Biblioteka e armimit$' 'Text'); $b = Win 'Biblioteka e armimit$'; Settle 60
  $e = @(Els '' 'Edit' $b | Sort-Object T)[0]; [Inp]::Click($e.X, $e.Y); Keys 'romb'; Start-Sleep 1; [void](Click 'romb' 'Text' 8 $b); Settle 60
  $n = AtRow '^NEd$' 'Edit' '' 0 $b; SetBox $n '9000'; Settle 60; $v = (Get-One '^(KALON|NUK KALON):' 'Text' 10 $b).Name; Shot 'biblioteka_NEd_9000'; if ($v -notmatch 'NUK KALON') { throw "NEd = 9000 kN: $v" }
  [void](Click '^Eksporto' 'Button' 5 $b); [void](Click '^DWG…$' '' 5); SaveAs "$Out\biblioteka_romb.dwg"; $t = (Get-One '^(U ruajtën|GABIM|Asnjë)' 'Text' 60 $b).Name; CloseWin $b; NoBox; "$v · $t"
}

# --------------------------------------------------------------- ekran laptopi
Step 'ekrani 1366x768 (laptop)' {
  $r = [Inp]::Screen(1366, 768); Start-Sleep 2; Front (Win '^Vaeku Studio$'); [void](Click 'Projekt demo' 'Text'); [void](Click '^Ndërtesë 7 kate' ''); [void](Main-Status '^(Gati:|GABIM)' 120); Settle; Shot 'laptop_ballina'
  [void](Click '^Hap armimin$' 'Button'); [void](Arm); Settle 90; Shot 'laptop_armimi'; CloseWin (Arm); NoBox; $r
}
}
Step 'mbyllja e programit' { CloseWin (Win '^Vaeku Studio$'); [void]$script:p.WaitForExit(10000); if (-not $script:p.HasExited) { throw 'programi nuk u mbyll' }; "kodi $($script:p.ExitCode)" }
