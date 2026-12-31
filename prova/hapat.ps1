# Hapat e provës (thirret nga studio_ui.ps1)
Say "Windows: $([Environment]::OSVersion.VersionString) · gjuha $((Get-Culture).Name) · PowerShell $($PSVersionTable.PSVersion) · $([Inp]::Screen(1920, 1080))"
Start-Sleep 2
Say "ekrani: $([System.Windows.Forms.SystemInformation]::VirtualScreen.Size)"

# GitHub ndonjëherë përgjigjet 503 për pak sekonda: shkarkimi provohet përsëri, që prova të mos rrëzohet pa e hapur programin
function Shkarko([scriptblock]$marrja) {
  for ($i = 1; ; $i++) {
    try { return & $marrja }
    catch { if ($i -ge 5) { throw }; Say "shkarkimi nuk shkoi ($($_.Exception.Message)), provohet përsëri"; Start-Sleep (5 * $i) }
  }
}

Step 'instalimi' {
  if ($script:only -eq 'mjetet') {
    # komandat e para që iu dhanë Urimit, fjalë për fjalë: duhet të punojnë ende
    $z = "$env:TEMP\VaekuStudio.zip"
    Shkarko { Invoke-WebRequest https://github.com/tatinoka92-prog/VaekuCad/releases/download/latest/VaekuStudio.zip -OutFile $z -UseBasicParsing }
    Expand-Archive $z $env:LOCALAPPDATA -Force
    $exe = "$env:LOCALAPPDATA\VaekuStudio\VaekuStudio.exe"
    $l = (New-Object -ComObject WScript.Shell).CreateShortcut([Environment]::GetFolderPath('Desktop') + "\VAEKU struct.lnk")
    $l.TargetPath = $exe
    $l.Save()
    & $exe
  }
  else { Shkarko { irm https://raw.githubusercontent.com/tatinoka92-prog/VaekuCad/main/studio.ps1 } | iex }   # rreshti i vetëm te README
  $script:p = Until { Get-Process VaekuStudio -ErrorAction SilentlyContinue | Select-Object -First 1 } 20 'procesi VaekuStudio'
  [void](Win $Kryesorja 40)
  "$(@(Get-ChildItem "$env:LOCALAPPDATA\VaekuStudio" -Recurse -File).Count) skedarë, $([int]((Get-ChildItem "$env:LOCALAPPDATA\VaekuStudio" -Recurse -File | Measure-Object Length -Sum).Sum / 1MB)) MB"
}
if (Pjesa 'kolonat') {
Step 'mbyllja dhe hapja nga ikona në desktop' {
  CloseWin (Win $Kryesorja); [void]$script:p.WaitForExit(10000)
  if (-not $script:p.HasExited) { throw 'programi nuk u mbyll' }
  $script:p = $null
  Invoke-Item ([Environment]::GetFolderPath('Desktop') + '\VAEKU struct.lnk')
  $script:p = Until { Get-Process VaekuStudio -ErrorAction SilentlyContinue | Select-Object -First 1 } 20 'procesi VaekuStudio'
  [void](Win $Kryesorja 40); Settle; Dump 'ballina'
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
  # etiketa dhe fusha lexohen në dy çaste: kur paneli po rirregullohet, provohet sërish me etiketën e re
  $end = (Get-Date).AddSeconds(8)
  while ($true) {
    $l = Get-One $label 'Text' 10 $root
    $r = @(Els $name $type $root | Where-Object { [Math]::Abs($_.Y - $l.Y) -le 14 -and $_.X -gt $l.L -and $_.L -lt $l.L + 440 -and -not $_.Off } | Sort-Object L)
    if ($r.Count -gt $k) { return $r[$k] }
    if ((Get-Date) -gt $end) { throw "te rreshti '$($l.Name)' nuk ka $type '$name'" }
    Start-Sleep -Milliseconds 300
  }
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
# hap një demo nga Ballina; ndryshimet e demos së mëparshme nuk ruhen (programi pyet për to)
function Demo([string]$rx) { Front (Win $Kryesorja); [void](Click 'Projekt demo' 'Text'); [void](Click $rx '' 6); if (Box '^(No|Jo)$' 2) { Start-Sleep 1 }; $t = Main-Status '^(Gati:|GABIM)' 120; Settle; if ($t -match '^GABIM') { throw $t }; $t }
function NoBox { $t = Box '' 0; if ($t) { Keys '{ESC}'; throw "dialog i papritur: $t" } }
function Id([string]$id, [int]$sec = 10) { $kushti = New-Object System.Windows.Automation.PropertyCondition($AE::AutomationIdProperty, $id); Until { (Arm).FindFirst($TS::Descendants, $kushti) } $sec "elementi '$id'" }
function KlikId([string]$id) { $e = Id $id; if (-not $e.Current.IsEnabled) { return $false }; $b = $e.Current.BoundingRectangle; [Inp]::Click([int]($b.X + $b.Width / 2), [int]($b.Y + $b.Height / 2)); $true }
# teksti te paneli djathtas (lista dhe vizatimi mund të kenë të njëjtin tekst)
function Paneli([string]$rx) { (Until { @(Els $rx 'Text' (Arm) | Where-Object { -not $_.Off -and $_.L -gt (Arm).Current.BoundingRectangle.Right - 440 }) } 10 "te paneli '$rx'")[0].Name }
# prerja e kolonës te Armimi: skajet e betonit (piksela të ekranit), sa shufra dhe stafa
function Kolbenku { $e = Id 'benkKolona'; $b = $e.Current.BoundingRectangle; $s = $e.Current.ItemStatus; if ($s -notmatch '^prerja (-?\d+) (-?\d+) (-?\d+) (-?\d+) lartesia (-?\d+) (-?\d+) (-?\d+) shufra (\d+) stafa (\d+)$') { throw "prerja e kolonës: '$s'" }; @{ L = [int]$b.X + [int]$Matches[1]; R = [int]$b.X + [int]$Matches[2]; T = [int]$b.Y + [int]$Matches[3]; B = [int]$b.Y + [int]$Matches[4]; N = [int]$Matches[8]; S = [int]$Matches[9] } }
# blloku i fletës nën maus: kërkon me radhë pika derisa shiriti poshtë shkruan "Blloku: …"
function FindBlock([string]$rx) {
  # vendi i fletës brenda pamjes ("zmadhimi 3.2 vendi 10;900"): fleta e plotë rri në mes, e zmadhuara mbush gjithë pamjen
  $f = (Arm).FindFirst($TS::Descendants, (New-Object System.Windows.Automation.PropertyCondition($AE::AutomationIdProperty, 'fleta'))); $w = $f.Current.BoundingRectangle; $m = 12
  if ($f.Current.ItemStatus -match ' vendi (-?\d+);') { $m = [Math]::Min([int]($w.Width / 3), [Math]::Max(12, [int]$Matches[1] + 8)) }
  $x0 = [int]$w.X + $m; $x1 = [int]$w.Right - $m; $y0 = [int]$w.Y + 12; $y1 = [int]$w.Bottom - 12
  $st = (Arm).FindFirst($TS::Descendants, (New-Object System.Windows.Automation.PropertyCondition($AE::AutomationIdProperty, 'gjendja')))
  for ($y = $y0; $y -lt $y1; $y += 30) { for ($x = $x0; $x -lt $x1; $x += 30) {
    [Inp]::SetCursorPos($x, $y); Start-Sleep -Milliseconds 25; $t = $st.Current.Name
    # teksti mund të jetë ende i pikës së mëparshme (p.sh. pas zmadhimit): miu lëviz pak dhe pyetet sërish
    if ($t -match $rx) { [Inp]::Move($x + 2, $y + 2); Start-Sleep -Milliseconds 150; [Inp]::Move($x, $y); Start-Sleep -Milliseconds 150; $t = $st.Current.Name }
    if ($t -match $rx) { return [pscustomobject]@{ X = $x; Y = $y; Name = ($t -replace ' – tërhiqe.*', '') } }
  } }
  throw "në fletë nuk u gjet blloku '$rx'"
}

# "Kopjo armimin te…": lista djathtas, prova e armimit te tipi i parë, mbyllja pa vendosur asgjë
function KopjoTe([string]$ikona, [string]$emri) {
  if (-not (KlikId $ikona)) { throw 'ikona "Kopjo armimin te…" është e fikur' }; Settle; NoBox
  try { $e = Id 'kopjoTe1' 6 } catch { $t = Txt '^Asnjë '; [void](KlikId 'kopjoMbyll'); Settle; return $t }
  $n = $e.Current.Name; $b = $e.Current.BoundingRectangle; [Inp]::Click([int]($b.X + 8), [int]($b.Y + $b.Height / 2)); Settle; NoBox; $t = Txt '^(✓ kalon|✗ |pa armim)'; Shot $emri; [void](KlikId 'kopjoMbyll'); Settle; NoBox; "$n · $t"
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
  SetBox (AtRow '^Seksioni b × h' 'Edit') '50x70'; Settle; NoBox; $t = Paneli '^\d+×\d+ · '; if ($t -notmatch '^50×70') { throw $t }
  [void](Click '^Kthe seksionin e modelit$' 'Button' 5); Settle; NoBox; "$t → $(Paneli '^\d+×\d+ · ')"
}
Step 'kolonat: ruajtja me Ctrl+S' {
  Keys '^s'; $t = Txt '^(U ruajt|GABIM|Projekti u ringarkua)'; Settle; NoBox; if ($t -notmatch '^U ruajt') { throw $t }
  "$t · $(Txt '^Me dorë')"
}
# Armimi i kolonës: shufra me maus te faqja, shpërndarja, Ctrl+Z / Ctrl+Y, kati tjetër pa ruajtur dhe kthimi, ruajtja
Step 'kolonat: Armimi – shufra me maus, kati tjetër dhe ruajtja' {
  $a = Kolbenku; $v0 = Banner; if (-not (KlikId 'kolShufer')) { throw 'mjeti Shufër është i fikur' }; $b = $a
  # vendi i lirë midis dy shufrave të faqes së majtë: provohen disa lartësi
  foreach ($q in 0.2, 0.26, 0.32, 0.38, 0.44) { [Inp]::Click([int]($a.L + 10), [int]($a.B - ($a.B - $a.T) * $q)); Settle; NoBox; $b = Kolbenku; if ($b.N -gt $a.N) { break } }
  if ($b.N -le $a.N) { throw "asnjë shufër e re: $($a.N) · $((Id 'kolUdhezimi').Current.Name)" }; Keys '{ESC}'; Shot 'kolonat_shufra'
  [void](KlikId 'kolShperndaj'); Settle; NoBox; $v1 = Banner; Keys '^z'; Settle; Keys '^z'; Settle; $c = Kolbenku; if ($c.N -ne $a.N) { throw "Ctrl+Z: $($c.N) shufra, ishin $($a.N)" }
  Keys '^y'; Settle; $c = Kolbenku; if ($c.N -ne $b.N) { throw "Ctrl+Y: $($c.N) shufra, ishin $($b.N)" }
  [void](KlikId 'segmenti4'); Settle; NoBox; $k = Kolbenku; Shot 'kolonat_kati_tjeter'; if ($k.N -eq $b.N) { throw "KATI 3 ka $($k.N) shufra, si THEMELI i ndryshuar" }; [void](KlikId 'segmenti1'); Settle; NoBox; $c = Kolbenku; if ($c.N -ne $b.N) { throw "pas kthimit te THEMELI: $($c.N) shufra, ishin $($b.N)" }
  Keys '^s'; $t = Txt '^(U ruajt|GABIM|Asnjë)'; Settle; NoBox; if ($t -notmatch '^U ruajt') { throw $t }; $c = Kolbenku; if ($c.N -ne $b.N) { throw "pas ruajtjes: $($c.N) shufra, ishin $($b.N)" }
  "$v0 → $v1 · $($a.N) → $($b.N) shufra, $($b.S) stafa · KATI 3 $($k.N) · $t"
}
Step 'kolonat: Kopjo armimin te… – lista dhe prova' { KopjoTe 'kolKopjoTe' 'kolonat_kopjo_te' }
Step 'fleta: zvarritja e një blloku me maus' {
  if (-not (KlikId 'pamja_Fleta')) { throw 'Fleta është e fikur' }; Settle 90; NoBox; Shot 'kolonat_fleta'
  $b = FindBlock '^Blloku: prerja'; [Inp]::Drag($b.X, $b.Y, $b.X - 60, $b.Y + 40); Start-Sleep -Milliseconds 500; NoBox
  Txt 'zhvendosur '
}
Step 'fleta: fshirja me Delete dhe kthimi' {
  $b = FindBlock '^Blloku: vendndodhja'; [Inp]::Click($b.X, $b.Y); Start-Sleep -Milliseconds 400; Keys '{DELETE}'; $t = Txt 'u fshi nga fleta'; Shot 'fleta_pas_fshirjes'
  [void](Click 'blloqet në vendet e pluginit' 'Button' 5); Settle; NoBox; "$t"
}
# zmadhimi dhe vendi i fletës (ItemStatus i pamjes): "zmadhimi 3.2 vendi 10;900 zgjedhur 1"
function FletaTani { $f = (Arm).FindFirst($TS::Descendants, (New-Object System.Windows.Automation.PropertyCondition($AE::AutomationIdProperty, 'fleta'))); $f.Current.ItemStatus }
Step 'fleta: zgjedhja e një prerjeje nuk e lëviz pamjen' {
  $b = FindBlock '^Blloku: prerja'; [Inp]::Wheel($b.X, $b.Y, 5); Start-Sleep -Milliseconds 700; $a = FletaTani
  $done = 0
  foreach ($n in 1..2) {
    $b = FindBlock '^Blloku: prerja'; [Inp]::Click($b.X, $b.Y); Settle; NoBox; $c = FletaTani
    if (($a -replace ' zgjedhur.*', '') -ne ($c -replace ' zgjedhur.*', '')) { throw "pamja lëvizi: para '$a', pas '$c'" }
    if ($c -notmatch 'zgjedhur 1') { throw "prerja nuk mbeti e zgjedhur: $c" }; $done++
  }
  Shot 'fleta_prerja_e_zgjedhur'; [void](Click '^Fleta$' 'Button' 5 (Arm)); Settle; "$done klikime · $c"
}
Step 'fleta: grupi me Ctrl, Align vertikalisht, Ctrl+Z' {
  $p1 = FindBlock '^Blloku: prerja 1-1'; [Inp]::Drag($p1.X, $p1.Y, $p1.X - 40, $p1.Y); Start-Sleep -Milliseconds 400; [void](Txt 'zhvendosur ')
  $p2 = FindBlock '^Blloku: prerja 2-2'; [Inp]::Click($p2.X, $p2.Y); Settle; NoBox
  $p1 = FindBlock '^Blloku: prerja 1-1'; [Inp]::CtrlClick($p1.X, $p1.Y); Start-Sleep -Milliseconds 400; $n = Txt '^Zgjedhur 2 blloqe'; Shot 'fleta_grupi'
  if (-not (KlikId 'rreshto_qender')) { throw 'Rreshto qendër nuk ndizet me dy blloqe' }; $t = Txt 'u rreshtuan 2 blloqe'; Shot 'fleta_align_vertikalisht'
  Keys '^z'; $u = Txt '^U kthye ndryshimi'; Settle; NoBox; "$n // $t // $u"
}
Step 'fleta: dritarja e zgjedhjes me maus dhe Align të dyja' {
  $f = (Arm).FindFirst($TS::Descendants, (New-Object System.Windows.Automation.PropertyCondition($AE::AutomationIdProperty, 'fleta'))).Current.BoundingRectangle
  [Inp]::Drag([int]$f.X + 4, [int]$f.Y + 4, [int]$f.Right - 6, [int]$f.Bottom - 6); Start-Sleep -Milliseconds 500; $n = Txt '^Zgjedhur \d+ blloqe'; Shot 'fleta_dritarja_e_zgjedhjes'
  Keys '{ESC}'; Start-Sleep -Milliseconds 300; if ((FletaTani) -notmatch 'zgjedhur 0') { throw "Esc nuk e hoqi zgjedhjen: $(FletaTani)" }
  $p1 = FindBlock '^Blloku: prerja 1-1'; [Inp]::Click($p1.X, $p1.Y); Settle; $p2 = FindBlock '^Blloku: prerja 2-2'; [Inp]::CtrlClick($p2.X, $p2.Y); Start-Sleep -Milliseconds 300; $p3 = FindBlock '^Blloku: prerja 3-3'; [Inp]::CtrlClick($p3.X, $p3.Y); Start-Sleep -Milliseconds 300
  if (-not (KlikId 'rreshto_rrjete')) { throw 'Rrjeta nuk ndizet me tri blloqe' }; $t = Txt '(u rreshtuan|janë tashmë)'; Keys '{ESC}'; [void](Click 'blloqet në vendet e pluginit' 'Button' 5); Settle; NoBox; "$n // $t"
}
# Grupo: dy prerje bëhen një copë, zgjidhen me një klikim, rreshtohen me të tretën; Alt+klik merr njërën; zbërthimi
Step 'fleta: Ctrl+G, grupi rreshtohet si një copë, shpërndarja me hap, Ctrl+Shift+G' {
  $p1 = FindBlock '^Blloku: prerja 1-1'; [Inp]::Click($p1.X, $p1.Y); Settle; $p2 = FindBlock '^Blloku: prerja 2-2'; [Inp]::CtrlClick($p2.X, $p2.Y); Start-Sleep -Milliseconds 300
  Keys '^g'; $g = Txt '^U grupuan 2 blloqe'; Keys '{ESC}'; Start-Sleep -Milliseconds 300
  $p3 = FindBlock '^Blloku: prerja 3-3'; [Inp]::Click($p3.X, $p3.Y); Settle; $p1 = FindBlock '^Blloku: prerja 1-1'; [Inp]::CtrlClick($p1.X, $p1.Y); Start-Sleep -Milliseconds 300; $n = Txt '^Zgjedhur 3 blloqe'; Shot 'fleta_grup_ctrl_g'
  if (-not (KlikId 'rreshto_majtas')) { throw 'Rreshto majtas nuk ndizet' }; $t = Txt '(u rreshtuan 3|janë tashmë)'; Shot 'fleta_grup_rreshtuar'
  Keys '^+g'; $z = Txt '^Grupi u zbërthye'
  # kur prerjet ishin tashmë në një vijë, asgjë nuk lëvizi dhe butoni i kthimit nuk del: blloqet rreshtohen edhe sipër, që të ketë ç'të kthehet
  if ($t -match 'janë tashmë') { if (-not (KlikId 'rreshto_siper')) { throw 'Rreshto sipër nuk ndizet' }; $t = "$t // $(Txt 'u rreshtuan \d')" }
  Keys '{ESC}'; [void](Click 'blloqet në vendet e pluginit' 'Button' 5); Settle; NoBox; "$g // $n // $t // $z"
}
Step 'vijat e holla: ndezur, fikur, ndezur' {
  Shot 'vijat_e_holla'; [void](Click '^Vija të holla$' 'Button' 5 (Arm)); Start-Sleep 1; Shot 'vijat_trashesia_reale'; [void](Click '^Vija të holla$' 'Button' 5 (Arm)); Start-Sleep -Milliseconds 500; NoBox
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
  Pick $c[1] '^1:75'; Settle 90; NoBox; Shot 'shkalla_75'; $t = Val $c[1]; if ($t -notmatch '^1:75') { throw "shkalla mbeti '$t'" }
  $c = @(Els '' 'ComboBox' (Arm) | Where-Object { $_.T -lt (Arm).Current.BoundingRectangle.Y + 160 } | Sort-Object L)
  Pick $c[1] '^Auto'; Settle 90; NoBox; $t
}
Step 'kolonat: ruajtja te kati tjetër nuk prek THEMELI-n' {
  [void](KlikId 'segmenti1'); Settle; NoBox; $b0 = Txt '^Gjithsej '; [void](KlikId 'segmenti4'); Settle; NoBox; $b3 = Txt '^Gjithsej '
  [void](Click '^Ruaj ndryshimet$' 'Button' 5 (Arm)); Start-Sleep -Milliseconds 500; Settle; NoBox; [void](KlikId 'segmenti1'); Settle; NoBox; $b1 = Txt '^Gjithsej '
  if ($b0 -ne $b1) { throw "THEMELI para: $b0, pas ruajtjes te KATI 3: $b1" }; "THEMELI $b1 · KATI 3 $b3"
}
Step 'kolonat: kati tjetër dhe kolona tjetër' {
  [void](KlikId 'segmenti4'); Settle; NoBox; $f3 = Txt '^KATI 3 · h'
  $k = @(Els '^K2  ' 'Text' (Arm))[0]; [Inp]::Click($k.X, $k.Y); Settle; NoBox; $t = Txt '^K\d+ – '; if ($t -notmatch '^K2') { throw $t }; "$f3 · $t"
}
Step 'kolonat: kërkimi' { $e = @(Els '' 'Edit' (Arm) | Sort-Object T)[0]; [Inp]::Click($e.X, $e.Y); Keys 'K3'; [void](Until { @(Els '^K\d+  ' 'Text' (Arm)).Count -eq 1 } 10 'vetëm rreshti K3'); $t = @(Els '^K\d+  ' 'Text' (Arm))[0].Name; if ($t -notmatch '^K3') { throw $t }; Keys '^a'; Keys '{DELETE}'; [void](Until { @(Els '^K\d+  ' 'Text' (Arm)).Count -ge 3 } 10 'lista pa kërkim'); "$t nga $(@(Els '^K\d+  ' 'Text' (Arm)).Count)" }
Step 'eksporti i një kolone (DWG)' {
  [void](Click '^Eksporto në CAD' 'Button' 5 (Arm)); [void](Click '^Vetëm K' 'Button' 8); [void](Click '^Eksporto…$' 'Button' 5); SaveAs "$Out\K2.dwg"
  $t = Txt '^(U ruajtën|GABIM|Asnjë|Skedari është)'; if (-not (Test-Path "$Out\K2.dwg")) { throw $t }; "$t $([int]((Get-Item "$Out\K2.dwg").Length / 1KB)) KB"
}
Step 'eksporti i tabelës (CSV)' { [void](Click '^Eksporto tabelën' 'Button' 5 (Arm)); SaveAs "$Out\kolonat.csv"; $t = Txt '^(Tabela u ruajt|GABIM)'; (Get-Content "$Out\kolonat.csv" -Encoding UTF8 | Select-Object -First 2) -join ' // ' }
Step 'eksporti i tabelës (Excel)' {
  [void](Click '^Eksporto tabelën' 'Button' 5 (Arm)); SaveAs "$Out\kolonat.xlsx"; $t = Txt '^(U ruajtën tabelat|GABIM|Skedari nuk)' 60; if (-not (Test-Path "$Out\kolonat.xlsx")) { throw $t }
  $s = Xl-Sheets "$Out\kolonat.xlsx"; if ($s -notcontains 'HEKURI KOLONAT' -or $s -contains 'HEKURI TRARËT') { throw ($s -join ', ') }; $s -join ', '
}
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
# rreshtat e listës majtas
function Rreshtat { @(Els '' 'ListItem' (Arm) | Where-Object { $_.On -and $_.L -lt (Arm).Current.BoundingRectangle.X + 100 -and -not $_.Off } | Sort-Object T) }
function Verdikti { Txt '^(KALON|NUK KALON|PA ARMIM)' }
# çfarë është caktuar me dorë te kati (karta mund të jetë poshtë, jashtë pamjes)
function Dora { @(Els '^Te ky kat i ke caktuar ti: ' 'Text' (Arm) | ForEach-Object Name)[0] }
# vendi i murit dhe i rreshtave të koloncinës te dritarja "Armimi" (ItemStatus i pamjes), sa shufra dhe stafa të brendshme ka
function Muri {
  $e = Id 'benkMuri'; $b = $e.Current.BoundingRectangle; $s = $e.Current.ItemStatus; if ($s -notmatch '^muri (-?\d+) (-?\d+) (-?\d+) (-?\d+) prerja (-?\d+) shufra (\d+) stafa (\d+) koloncina (-?\d+) ?(.*)$') { throw "pamja e murit: '$s'" }
  $m = $Matches; $x = @($m[9] -split ' ' | Where-Object { $_ } | ForEach-Object { [int]$b.X + [int]$_ })
  @{ L = [int]$b.X + [int]$m[1]; R = [int]$b.X + [int]$m[2]; T = [int]$b.Y + [int]$m[3]; B = [int]$b.Y + [int]$m[4]; N = [int]$m[6]; S = [int]$m[7]; Y = [int]$b.Y + [int]$m[8]; X = $x }
}
# ndryshon rrjetën vertikale të katit, shikon kontrollin, ruan; rrjeta e re mbetet
function Rrjeta([string]$emri, [int]$d) {
  if ($script:skeda -ne $emri) { throw "skeda '$emri' nuk është e hapur" }; [void](KlikId 'pamja_Armimi'); Settle; NoBox; $v0 = Verdikti; [void](Muri)
  foreach ($q in $d, ($d + 2)) { if (-not (KlikId "rrjetaV$q")) { throw "Ø$q vertikale është e fikur" }; Settle; NoBox; $t = Dora; if ($t) { break } }   # Ø$d mund ta ketë vetë programi
  if ($t -notmatch 'rrjeta') { throw "karta 'Me dorë': '$t'" }; $v1 = Verdikti; Shot "${emri}_ndryshimi"
  [void](Click '^Ruaj ndryshimet$' 'Button' 5 (Arm)); $r = Txt '^(U ruajt|GABIM|Asnjë)'; Settle 120; NoBox; if ($r -notmatch '^U ruajt') { throw $r }; if ((Dora) -notmatch 'rrjeta') { throw 'rrjeta humbi pas ruajtjes' }; "$v0 → $v1 · $t · $r"
}
if (Pjesa 'muret') {
Step 'muret: demo me kafaz ashensori' {
  $t = Demo '^Kafaz ashensori'
  [void](Click '^Hap armimin$' 'Button'); [void](Arm); Settle 90; if (@(Els '^MURET · ' 'Text' (Arm)).Count -eq 0) { [void](Click '^Muret$' 'Button' 5 (Arm)); Settle 90 }; NoBox; Dump 'muret'; "$t · $(Txt '^MURET')"
}
Step 'muret: Armimi – rrjeta e një kati dhe zbrapsja' {
  $script:skeda = 'muret'; [void](KlikId 'segmenti2'); Settle; NoBox; $v0 = Verdikti; [void](Muri); Shot 'muret_armimi'
  if (-not (KlikId 'rrjetaV14')) { throw 'Ø14 vertikale është e fikur' }; Settle; NoBox; $t = Dora; if ($t -notmatch 'rrjeta') { throw "karta 'Me dorë': '$t'" }; $v1 = Verdikti; [void](KlikId 'segmenti3'); Settle; NoBox
  if (Dora) { throw 'rrjeta u ndryshua edhe te kati tjetër' }; [void](KlikId 'segmenti2'); Settle; NoBox; [void](KlikId 'murZbraps'); Settle; NoBox
  if (Dora) { throw 'Ctrl+Z nuk e ktheu rrjetën e programit' }; "$v0 → $v1 · $t"
}
Step 'muret: Armimi – shufra me maus, stafa C, Ctrl+Z dhe ruajtja' {
  $a = Muri; if (-not (KlikId 'murVertikale')) { throw 'mjeti Vertikale është i fikur' }; $x = [int](($a.L + $a.R) / 2)
  [Inp]::Click($x, $a.B - 12); Start-Sleep -Milliseconds 500; $u = (Id 'murUdhezimi').Current.Name; [Inp]::Click($x, [int]($a.B - ($a.B - $a.T) * 0.6)); Settle; NoBox; Keys '{ESC}'; Keys '{ESC}'; $b = Muri; Shot 'muret_shufra'; if ($b.N -ne $a.N + 1) { throw "shufra: $($a.N) → $($b.N) ($u)" }
  if ($b.X.Count -lt 4) { throw "koloncina ka $($b.X.Count) rreshta" }; if (-not (KlikId 'murC')) { throw 'mjeti C është i fikur' }; [Inp]::Click($b.X[2], $b.Y); Settle; NoBox; Keys '{ESC}'; $c = Muri; Shot 'muret_stafa_C'; if ($c.S -ne $b.S + 1) { throw "stafa: $($b.S) → $($c.S)" }
  Keys '^z'; Settle; $d = Muri; if ($d.S -ne $b.S) { throw "Ctrl+Z: $($d.S) stafa, ishin $($b.S)" }; Keys '^y'; Settle; $d = Muri; if ($d.S -ne $c.S) { throw "Ctrl+Y: $($d.S) stafa, ishin $($c.S)" }; $v = Verdikti
  [void](Click '^Ruaj ndryshimet$' 'Button' 5 (Arm)); $t = Txt '^(U ruajt|GABIM|Asnjë)'; Settle 120; NoBox; if ($t -notmatch '^U ruajt') { throw $t }; $d = Muri; if ($d.N -ne $c.N -or $d.S -ne $c.S) { throw "pas ruajtjes: $($d.N) shufra dhe $($d.S) stafa, ishin $($c.N) dhe $($c.S)" }
  if (-not (KlikId 'pamja_Fleta')) { throw 'Fleta është e fikur' }; Settle 90; NoBox; Shot 'muret_fleta_dore'; $f = Txt '^K-M-\d'; [void](KlikId 'pamja_Armimi'); Settle; NoBox; "$v · $($a.N) → $($c.N) shufra · $($b.S) → $($c.S) stafa · $f · $t"
}
Step 'muret: Optimizo fletët në A3 – si dalin, blloku me maus, Pamja, kthimi te Auto' {
  [void](KlikId 'pamja_Fleta'); Settle 90; NoBox; $k0 = Txt '^K-M-\d+ · (\d+ fletë për )?M1$'; [void](KlikId 'optimizo'); Settle; [void](KlikId 'optimizoShiko')
  $a3 = Until { $n = (Id 'optimizoA3').Current.Name; if ($n -match '^A3 (\d+) fletë') { $n } } 120 'si dalin në A3'; Settle 90; $nA = [int]([regex]::Match((Id 'optimizoAuto').Current.Name, '(\d+) fletë').Groups[1].Value); $n3 = [int]([regex]::Match($a3, '(\d+) fletë').Groups[1].Value); Shot 'optimizo_provat'
  if ($n3 -le $nA) { throw "A3 $n3 fletë, Auto $nA" }; [void](KlikId 'optimizoA3'); [void](KlikId 'optimizoBej'); Settle 120; NoBox; $s = Txt '^Fletët K-M: A3'; $k3 = Txt '^K-M-\d+ · (\d+ fletë për )?M1$'; Shot 'optimizo_a3'; if ($k3 -eq $k0) { throw "pas optimizimit fleta mbeti '$k3'" }
  # blloku i lëvizur rri te fleta e re: formati nuk kthehet
  $b = FindBlock '^Blloku: '; [Inp]::Drag($b.X, $b.Y, $b.X + 12, $b.Y + 10); Start-Sleep -Milliseconds 500; NoBox; $z = Txt 'zhvendosur '; Settle 90; $k = Txt '^K-M-\d+ · (\d+ fletë për )?M1$'; if ($k -ne $k3) { throw "pas zhvendosjes '$k', ishte '$k3'" }
  [void](KlikId 'pamja_Prerjet'); Settle 90; NoBox; Shot 'optimizo_prerjet'; [void](KlikId 'pamja_Pamja'); Settle; [void](KlikId 'pamja_Fleta'); Settle
  [void](KlikId 'optimizoAuto'); [void](KlikId 'optimizoBej'); Settle 120; NoBox; $k1 = Txt '^K-M-\d+ · (\d+ fletë për )?M1$'; Shot 'optimizo_auto'; if ($k1 -ne $k0) { throw "te Auto '$k1', ishte '$k0'" }; [void](KlikId 'optimizo'); Settle; "$k0 → $k3 → $k1 · Auto $nA, A3 $n3 fletë · $z"
}
Step 'muret: elementi i dytë dhe 3D' {
  [void](KlikId 'pamja_Armimi'); Settle; NoBox
  $l = Rreshtat; if ($l.Count -lt 2) { throw "$($l.Count) rreshta në listë" }; [Inp]::Click($l[1].X, $l[1].T + 14); Settle 90; NoBox; Shot 'muri_2'; [void](Muri)
  [void](KlikId 'pamja_3D'); Settle 90; NoBox; Shot 'muri_3D'; "$($l.Count) rreshta në listë · $(Txt '^(KALON|NUK KALON|PA ARMIM)')"
}
Step 'muret: mbyllja' { CloseWin (Arm); NoBox }

}

# --------------------------------------------------------------- dritaret e tjera: një skedë për çdo komponent
# hap skedën: lista, fleta, pamja, prerjet, 3D
function Skeda([string]$kind, [string]$koka, [string]$emri) {
  $script:skeda = ''; if (-not (KlikId "skeda_$kind")) { throw "skeda $kind është e fikur" }; Settle 90; NoBox
  $h = Txt "(?-i)(?:$koka)"; $script:skeda = $emri; $n = (Rreshtat).Count; if ($n -eq 0) { throw 'lista bosh' }
  if ($kind -in 'traret', 'kafazi', 'bazamenti' -or (Tavoline)) { $b = Txt '^(KALON|NUK KALON|PA ARMIM)'; Shot "${emri}_armimi"; if (-not (KlikId 'pamja_Fleta')) { throw 'Fleta është e fikur' }; Settle 90; NoBox; $h = "$h · Armimi: $b" }
  Shot "${emri}_fleta"; Dump $emri; $r = "$h · $(Txt '^K-[A-Z]+-\d')"
  foreach ($s in 'Pamja', 'Prerjet', '3D') { if (KlikId "pamja_$s") { Settle 90; NoBox; Shot "${emri}_$s" } else { $r += " · pa $s" } }
  [void](KlikId 'pamja_Fleta'); Settle; $r
}
# elementi i hapur e ka skedën "Armimi"? (shkalla që nuk armohet vetë hapet te fleta, me panelin e vjetër)
function Tavoline { [bool]@(Els '^Armimi$' 'Button' (Arm) | Where-Object { -not $_.Off }).Count }
# plani i soletës te "Armimi": vendi i zeros dhe piksela për cm (ItemStatus), sa grupe duken, sa janë me dorë, sa të zgjedhura
function Soleta {
  $e = Id 'benkSoleta'; $b = $e.Current.BoundingRectangle; $s = $e.Current.ItemStatus; if ($s -notmatch '^plani (-?[\d.]+) (-?[\d.]+) ([\d.]+) grupe (\d+) dore (\d+) zgjedhur (\d+) nr (\d+) copa (\d+) shtresat (\S*)(?: zona (\d+) kufi (-?[\d.]+) (-?[\d.]+))?$') { throw "plani i soletës: '$s'" }
  $m = $Matches; $c = [Globalization.CultureInfo]::InvariantCulture; @{ X0 = $b.X + [double]::Parse($m[1], $c); Y0 = $b.Y + [double]::Parse($m[2], $c); K = [double]::Parse($m[3], $c); G = [int]$m[4]; D = [int]$m[5]; Z = [int]$m[6]; Nr = [int]$m[7]; C = [int]$m[8]; S = $m[9]; Zona = [int]$m[10]; KX = [double]::Parse("0$($m[11])".Replace('0-', '-'), $c); KY = [double]::Parse("0$($m[12])".Replace('0-', '-'), $c) }
}
function SolKlik([double]$x, [double]$y) { $a = Soleta; [Inp]::Click([int]($a.X0 + $a.K * $x), [int]($a.Y0 - $a.K * $y)); Start-Sleep -Milliseconds 500 }
# prerja me fushat (shkallë, rampë, pishinë, gropë, pilotë, kokë, themel, travetë): fusha e zgjedhur dhe ku klikohet secila
function KaFusha { [bool]@((Arm).FindAll($TS::Descendants, (New-Object System.Windows.Automation.PropertyCondition($AE::AutomationIdProperty, 'benkFusha'))) | Where-Object { -not $_.Current.IsOffscreen }).Count }
function Fushat { $e = Id 'benkFusha'; $b = $e.Current.BoundingRectangle; $s = $e.Current.ItemStatus; if ($s -notmatch '^zgjedhur=(.*?) gati=(\d)') { throw "prerja: '$s'" }; $z = $Matches[1]
  $l = @([regex]::Matches($s, '; ((?!pika )[^=]+)=(-?\d+),(-?\d+)') | ForEach-Object { @{ Emri = $_.Groups[1].Value; X = [int]($b.X + [int]$_.Groups[2].Value); Y = [int]($b.Y + [int]$_.Groups[3].Value) } }); @{ Z = $z; L = $l } }
# klik mbi shufrën e parë, Ø më i madh me shigjetë, Ctrl+Z / Ctrl+Y, kontrolli, ruajtja; fleta e merr dhe vlera mbetet
function FushaNdrysho([string]$emri) {
  [void](KlikId 'pamja_Armimi'); Settle 90; NoBox; $f = Fushat; if (-not $f.L.Count) { throw 'asnjë fushë te prerja' }; $k = $f.L[0]; $v0 = Verdikti; [Inp]::Click($k.X, $k.Y); Start-Sleep -Milliseconds 500; $z = (Fushat).Z; if ($z -ne $k.Emri) { throw "kliku mbi '$($k.Emri)' zgjodhi '$z'" }
  $kthe = 'fushaP_' + $k.Emri.Replace(' ', '_') + '_kthe'; function Dore { [bool]@((Arm).FindAll($TS::Descendants, (New-Object System.Windows.Automation.PropertyCondition($AE::AutomationIdProperty, $kthe)))).Count }
  if (Dore) { throw 'vlera ishte me dorë para provës' }; Keys '{UP}'; Settle 90; NoBox; if (-not (Dore)) { throw 'shigjeta lart nuk e ndryshoi Ø' }; $v1 = Verdikti; Shot "${emri}_ndryshimi"
  Keys '^z'; Settle 90; if (Dore) { throw 'Ctrl+Z nuk e ktheu' }; Keys '^y'; Settle 90; if (-not (Dore)) { throw 'Ctrl+Y nuk e solli' }
  [void](Click '^Ruaj ndryshimet$' 'Button' 5 (Arm)); $r = Txt '^(U ruajt|GABIM|Asnjë)'; Settle 120; NoBox; if ($r -notmatch '^U ruajt') { throw $r }; if (-not (Dore)) { throw 'pas ruajtjes vlera u kthye te programi' }
  if (-not (KlikId 'pamja_Fleta')) { throw 'Fleta është e fikur' }; Settle 90; NoBox; Shot "${emri}_fleta_dore"; $s = Txt '^K-[A-Z]+-\d'; [void](KlikId 'pamja_Armimi'); Settle 90; NoBox; "$($k.Emri) · $v0 → $v1 · $r · $s"
}
function DoraSoleta { @(Els '^Te kjo soletë i ke caktuar ti: ' 'Text' (Arm) | ForEach-Object Name)[0] }
# ndryshon rrjetën e poshtme X të soletës, shikon kontrollin, ruan; rrjeta e re mbetet
function SolRrjeta([string]$emri, [int]$d) {
  if ($script:skeda -ne $emri) { throw "skeda '$emri' nuk është e hapur" }; if (-not (Tavoline)) { return (Ndrysho $emri) }
  [void](KlikId 'pamja_Armimi'); Settle; NoBox; if (KaFusha) { return (FushaNdrysho $emri) }; Keys '{ESC}'; Keys '{ESC}'; Settle; $v0 = Verdikti; [void](Soleta)
  foreach ($q in $d, ($d + 2)) { if (-not (KlikId "solPX$q")) { throw "Ø$q është e fikur" }; Settle; NoBox; $t = DoraSoleta; if ($t) { break } }
  if (-not $t) { throw "karta 'Me dorë' nuk doli" }; $v1 = Verdikti; Shot "${emri}_ndryshimi"
  [void](Click '^Ruaj ndryshimet$' 'Button' 5 (Arm)); $r = Txt '^(U ruajt|GABIM|Asnjë)'; Settle 120; NoBox; if ($r -notmatch '^U ruajt') { throw $r }; if ((DoraSoleta) -ne $t) { throw "pas ruajtjes: $(DoraSoleta)" }; "$v0 → $v1 · $t · $r"
}
# ndryshon fushën e parë me hap (Ø10/20 → +5 cm) ose diametrin, shikon verdiktin, ruan dhe e kthen te auto
function Ndrysho([string]$emri) {
  if ($script:skeda -ne $emri) { throw "skeda '$emri' nuk është e hapur" }; if (Tavoline) { return (FushaNdrysho $emri) }
  $w = (Arm).Current.BoundingRectangle; $djathtas = $w.Right - 450
  $e = @(Els '' 'Edit' (Arm) | Where-Object { $_.L -gt $djathtas -and $_.W -lt 70 -and -not $_.Off -and $_.On } | Sort-Object T)
  $c = @(Els '' 'ComboBox' (Arm) | Where-Object { $_.L -gt $djathtas -and -not $_.Off -and $_.On } | Sort-Object T)
  $v0 = @(Els '^[✓×] (KALON|NUK KALON|PA ARMIM)' 'Text' (Arm) | ForEach-Object Name)[0]
  if ($e.Count) { $was = Val $e[0]; $new = if ($was -match '^\d+$') { [string]([int]$was + 1) } elseif ($was -match '^\d+x\d+$') { $was } else { '12' }; SetBox $e[0] $new }
  elseif ($c.Count) { [Inp]::Click([int]($c[0].L + $c[0].W - 9), $c[0].Y); Start-Sleep -Milliseconds 400; Keys '{DOWN}'; Keys '{ENTER}'; $was = 'zgjedhja'; $new = 'tjetra' }
  else { throw 'paneli nuk ka fusha' }
  Settle 90; NoBox; Shot "${emri}_ndryshimi"; $v1 = @(Els '^[✓×] (KALON|NUK KALON|PA ARMIM)' 'Text' (Arm) | ForEach-Object Name)[0]
  [void](Click '^Ruaj ndryshimet$' 'Button' 5 (Arm)); $t = Txt '^(U ruajt|GABIM|Asnjë)'; Settle 120; NoBox; if ($t -notmatch '^U ruajt') { throw $t }
  "$was → $new · $v0 → $v1 · $t"
}
function Tjetri([string]$emri) { if ($script:skeda -ne $emri) { throw "skeda '$emri' nuk është e hapur" }; $l = Rreshtat; if ($l.Count -lt 2) { return 'vetëm një rresht' }; [Inp]::Click($l[1].X, $l[1].T + 14); Settle 90; NoBox; Shot "${emri}_rreshti2"; if (Tavoline) { Verdikti } else { Txt '^K-[A-Z]+-\d' } }

if (Pjesa 'dritaret') {
Step 'dritaret: demo plan i plotë' { $t = Demo '^Plan i plotë'; Dump 'ballina_plani'; [void](Click '^Hap armimin$' 'Button'); [void](Arm); Settle 90; NoBox; $t }
Step 'trarët: pamjet' { Skeda 'traret' '^TRARËT · ' 'traret' }
# Armimi: vizatimi me maus mbi trau, stafat e një zone, zbrapsja dhe ruajtja; fleta e merr armimin e ri
function Benku { $e = Id 'benkPamja'; $b = $e.Current.BoundingRectangle; $s = $e.Current.ItemStatus; if ($s -notmatch '^trau (-?\d+) (-?\d+) (-?\d+) (-?\d+) shufra (\d+)$') { throw "pamja e traut: '$s'" }; @{ L = [int]$b.X + [int]$Matches[1]; R = [int]$b.X + [int]$Matches[2]; T = [int]$b.Y + [int]$Matches[3]; B = [int]$b.Y + [int]$Matches[4]; N = [int]$Matches[5] } }
function Vija([string]$x) { (Id $x).Current.Name }
function Kutia([string]$id, [string]$v) { $b = (Id $id).Current.BoundingRectangle; [Inp]::Click([int]($b.X + $b.Width / 2), [int]($b.Y + $b.Height / 2)); Keys '^a'; Keys $v; Keys '{ENTER}'; Settle; NoBox }
Step 'trarët: Armimi – shufra me maus, stafat, Ctrl+Z dhe ruajtja' {
  if ($script:skeda -ne 'traret') { throw "skeda 'traret' nuk është e hapur" }; [void](KlikId 'pamja_Armimi'); Settle; NoBox; $v0 = Txt '^(KALON|NUK KALON|PA ARMIM)'; $a = Benku
  [void](KlikId 'hekurDrejt'); $y = $a.B - 5; $x = [int]($a.L + ($a.R - $a.L) * 0.35); [Inp]::Click($x, $y); Start-Sleep -Milliseconds 500; $u = Vija 'udhezimi'; if ($u -notmatch 'pikën e dytë') { throw "pas klikimit të parë: $u" }
  Shot 'traret_vizatimi'; [Inp]::Click([int]($a.L + ($a.R - $a.L) * 0.65), $y); Settle; NoBox; $b = Benku; Keys '{ESC}'; $v1 = Txt '^(KALON|NUK KALON|PA ARMIM)'; Shot 'traret_shufra'; if ($b.N -ne $a.N + 1) { throw "shufra: $($a.N) → $($b.N)" }
  Keys '^z'; Settle; $c = Benku; if ($c.N -ne $a.N) { throw "Ctrl+Z: $($c.N) shufra, ishin $($a.N)" }; Keys '^y'; Settle; $c = Benku; if ($c.N -ne $b.N) { throw "Ctrl+Y: $($c.N) shufra" }
  [void](KlikId 'stafa4'); Settle; NoBox; Kutia 'zona1S' '9'; $v2 = Txt '^(KALON|NUK KALON|PA ARMIM)'; Shot 'traret_stafat'
  [void](Click '^Ruaj ndryshimet$' 'Button' 5 (Arm)); $t = Txt '^(U ruajt|GABIM|Asnjë)'; Settle 120; NoBox; if ($t -notmatch '^U ruajt') { throw $t }; $d = Benku; if ($d.N -ne $b.N) { throw "pas ruajtjes: $($d.N) shufra, ishin $($b.N)" }
  if (-not (KlikId 'pamja_Fleta')) { throw 'Fleta është e fikur' }; Settle 90; NoBox; Shot 'traret_fleta_dore'; $f = Txt '^K-[A-Z]+-\d'; [void](KlikId 'pamja_Armimi'); Settle
  "$v0 → $v1 → $v2 · $($a.N) → $($b.N) shufra · $f · $t"
}
Step 'trarët: Kopjo armimin te… – lista dhe prova' { KopjoTe 'benkKopjoTe' 'traret_kopjo_te' }
Step 'trarët: rreshti i dytë' {
  $l = Rreshtat; if ($l.Count -lt 2) { return 'vetëm një rresht' }; [Inp]::Click($l[1].X, $l[1].T + 14); Settle 90; NoBox; Shot 'traret_rreshti2'; [void](Benku); $s = @(Els '^segmenti ' 'Button' (Arm)); "$(Txt '^(KALON|NUK KALON|PA ARMIM)') · $($s.Count) segmente"
}
# "Nga fletë tjetër": lista e fletëve, një tra nga një fletë tjetër te ajo më bosh, zhvendosja, Ctrl+Z dhe kopja
Step 'trarët: një tra nga një fletë tjetër – prova, Zhvendose, Ctrl+Z, Bëj kopje' {
  if ($script:skeda -ne 'traret') { throw "skeda 'traret' nuk është e hapur" }
  function Fletet { @(Els '^K-B-\d+ .*\d+%' '' (Arm) | Where-Object { $_.Id -match '^fleta_K-B-\d+$' }) }
  [void](KlikId 'pamja_Fleta'); Settle 90; NoBox; [void](KlikId 'listaFletet'); $l = Until { $x = Fletet; if ($x.Count -gt 0) { $x } } 120 'lista e fletëve'; $l = @($l); Settle 90; Shot 'fletet_lista'; $n0 = $l.Count; if ($n0 -lt 2) { return "vetëm $n0 fletë K-B" }
  # lista mund të jetë më e gjatë se dritarja: klikohen vetëm fletët që duken të plota mbi shënimin poshtë listës
  $fund = (Until { @(Els '^Tërhiqe një element nga lista' 'Text' (Arm))[0] } 10 'shënimi poshtë listës').T
  $seen = @($l | Where-Object { -not $_.Off -and $_.T + $_.H -le $fund } | Sort-Object { [int]([regex]::Match($_.Name, '(\d+)%').Groups[1].Value) }); $h = $seen[0]; $code = $h.Id.Substring(6); [Inp]::Click($h.X, $h.T + 12); Settle 90; NoBox; [void](Txt "^$code · ")
  $g = @(Fletet | Where-Object { -not $_.Off -and $_.Id -ne $h.Id })[0]; $from = $g.Id.Substring(6); if (-not (KlikId "sille_$from")) { throw "Sille $from është e fikur" }; $p = Txt "^Nga $from · "; Settle 90; Shot 'fletet_prova'
  if (-not (KlikId 'fletaZhvendose')) { throw "prova: $p" }; $s = Txt ': u zhvendos'; Settle 120; NoBox; $n1 = @(Fletet).Count; Shot 'fletet_zhvendosur'; if ($n1 -gt $n0) { throw "$n0 → $n1 fletë" }
  Keys '^z'; $z = Txt '^U kthye vendosja'; Settle 120; NoBox; $n2 = @(Fletet).Count; if ($n2 -ne $n0) { throw "pas Ctrl+Z $n2 fletë, ishin $n0" }
  [void](KlikId "sille_$from"); [void](Txt "^Nga $from · "); Settle 90; [void](KlikId 'fletaKopje'); $k = Txt ': u kopjua'; Settle 120; NoBox; $n3 = @(Fletet).Count; Shot 'fletet_kopje'; if ($n3 -ne $n0) { throw "kopja: $n3 fletë, ishin $n0" }
  Keys '^z'; [void](Txt '^U kthye vendosja'); Settle 120; NoBox; [void](KlikId 'listaElementet'); Settle; "$p · $n0 → $n1 → $n2 fletë · $k"
}
Step 'soletat: pamjet' { Skeda 'soletat' '^SOLETAT · ' 'soletat' }
# Armimi: një grup shufrash me tre klikime, diametri i tij, zbrapsja, rrjeta dhe ruajtja; fleta e merr hekurin e ri
Step 'soletat: Armimi – shufra me maus, Ctrl+Z, rrjeta dhe ruajtja' {
  if ($script:skeda -ne 'soletat') { throw "skeda 'soletat' nuk është e hapur" }; [void](KlikId 'pamja_Armimi'); Settle; NoBox; $v0 = Verdikti; $a = Soleta
  [void](KlikId 'solDrejt'); SolKlik 1700 200; $u = Vija 'solUdhezimi'; if ($u -notmatch '^Kliko fundin') { throw "pas klikimit të parë: $u" }
  SolKlik 1950 200; $u = Vija 'solUdhezimi'; if ($u -notmatch '^Kliko deri ku shpërndahen') { throw "pas klikimit të dytë: $u" }; Shot 'soletat_vizatimi'; SolKlik 1950 350; Settle; NoBox
  $b = Soleta; if ($b.D -ne $a.D + 1 -or $b.Z -ne 1 -or $b.C -lt 5) { throw "grupi: me dorë $($a.D) → $($b.D), zgjedhur $($b.Z), copa $($b.C)" }; Keys '{ESC}'; [void](KlikId 'solGrO16'); Settle; NoBox; $v1 = Verdikti; Shot 'soletat_shufra'
  Keys '^z'; Settle; Keys '^z'; Settle; $c = Soleta; if ($c.D -ne $a.D) { throw "Ctrl+Z: $($c.D) grupe me dorë, ishin $($a.D)" }; Keys '^y'; Settle; Keys '^y'; Settle; $c = Soleta; if ($c.D -ne $b.D) { throw "Ctrl+Y: $($c.D) grupe me dorë" }
  $r = SolRrjeta 'soletat' 12; $d = Soleta; if ($d.D -ne $b.D) { throw "pas ruajtjes: $($d.D) grupe me dorë, ishin $($b.D)" }
  if (-not (KlikId 'pamja_Fleta')) { throw 'Fleta është e fikur' }; Settle 90; NoBox; Shot 'soletat_fleta_dore'; $f = Txt '^K-S-\d'; [void](KlikId 'pamja_Armimi'); Settle; "$v0 → $v1 · $r · $f"
}
Step 'soletat: rreshti i dytë' { Tjetri 'soletat' }
Step 'themeli: pamjet' { Skeda 'themeli' '^THEMELI' 'themeli' }
Step 'themeli: rrjeta te Armimi dhe ruajtja' { SolRrjeta 'themeli' 18 }
Step 'kafazi: pamjet' { Skeda 'kafazi' '^KAFAZI' 'kafazi' }
Step 'kafazi: rrjeta te Armimi dhe ruajtja' { Rrjeta 'kafazi' 14 }
Step 'dritaret: mbyllja' { CloseWin (Arm); NoBox }
}

if (Pjesa 'dritaret2') {
Step 'dritaret2: demo plan i plotë' { $t = Demo '^Plan i plotë'; [void](Click '^Hap armimin$' 'Button'); [void](Arm); Settle 90; NoBox; $t }
Step 'bazamenti: pamjet' { Skeda 'bazamenti' '^MURET E BAZAMENTIT|^BAZAMENTI' 'bazamenti' }
Step 'bazamenti: rrjeta te Armimi dhe ruajtja' { Rrjeta 'bazamenti' 14 }
Step 'shkallët: pamjet' { Skeda 'shkallet' '^SHKALLËT · ' 'shkallet' }
Step 'shkallët: ndryshimi dhe ruajtja' { Ndrysho 'shkallet' }
Step 'rampa: pamjet' { Skeda 'rampa' '^RAMPA' 'rampa' }
Step 'rampa: ndryshimi dhe ruajtja' { Ndrysho 'rampa' }
Step 'pishina: pamjet' { Skeda 'pishina' '^PISHINA' 'pishina' }
Step 'pishina: ndryshimi dhe ruajtja' { Ndrysho 'pishina' }
Step 'dritaret2: mbyllja' { CloseWin (Arm); NoBox }
}

if (Pjesa 'dritaret3') {
foreach ($d in @(@('^Pllakë themeli', 'radieri'), @('^Pilota dhe', 'pilotat'), @('^Themele të', 'themelet'))) {
  Step "themeli: demo $($d[1])" { $t = Demo $d[0]; [void](Click '^Hap armimin$' 'Button'); [void](Arm); Settle 90; NoBox; "$t · $(Skeda 'themeli' '^THEMELI' $d[1])" }
  Step "themeli: $($d[1]), ndryshimi" { SolRrjeta $d[1] 18 }
  Step "themeli: $($d[1]), rreshti i dytë" { Tjetri $d[1] }
  Step "themeli: $($d[1]), mbyllja" { CloseWin (Arm); NoBox }
}
Step 'themeli: demo mbi dy rrjeta' { $t = Demo '^Krah i kthyer'; [void](Click '^Hap armimin$' 'Button'); [void](Arm); Settle 90; NoBox; "$t · $(Skeda 'themeli' '^THEMELI' 'zonat')" }
Step 'themeli: kufiri i zonave me maus, Ctrl+Z, një kënd i vetëm dhe ruajtja' {
  [void](KlikId 'pamja_Armimi'); Settle; NoBox; $a = Soleta; if ($a.Zona -ne 2) { throw "zona: $($a.Zona)" }; $x = [int]($a.X0 + $a.K * $a.KX); $y = [int]($a.Y0 - $a.K * $a.KY)
  SolKlik $a.KX $a.KY; $a = Soleta; [Inp]::Drag($x, $y, $x + 2, [int]($y + 150 * $a.K)); Start-Sleep 1; Settle; NoBox; $b = Soleta; if ([Math]::Abs($a.KY - 150 - $b.KY) -gt 25) { throw "kufiri: $($a.KY) → $($b.KY)" }; $t = DoraSoleta; if ($t -notmatch 'kufiri i zonave') { throw "me dorë: '$t'" }; $v = Verdikti; Shot 'zonat_kufiri'
  Keys '^z'; Settle; $c = Soleta; if ([Math]::Abs($a.KY - $c.KY) -gt 1) { throw "Ctrl+Z: $($c.KY)" }; Keys '^y'; Settle
  if (-not (KlikId 'solNjeKend')) { throw 'një kënd: e fikur' }; Settle; NoBox; $z = (Soleta).Zona; if ($z -gt 1) { throw "një kënd: $z zona" }; Shot 'zonat_nje_kend'; Keys '^z'; Settle; if ((Soleta).Zona -ne 2) { throw 'Ctrl+Z pas një këndi' }
  [void](Click '^Ruaj ndryshimet$' 'Button' 5 (Arm)); $r = Txt '^(U ruajt|GABIM|Asnjë)'; Settle 120; NoBox; if ($r -notmatch '^U ruajt') { throw $r }; if ((DoraSoleta) -ne $t) { throw "pas ruajtjes: $(DoraSoleta)" }; "$v · $t · $r"
}
Step 'themeli: dy rrjeta, mbyllja' { CloseWin (Arm); NoBox }
Step 'shkallët: vërejtjet e modelit në faqen e parë' {
  $t = Demo '^Shkallë: të'; $k = (Get-One '^⚠ \d+ vërejtje' 'Text' 10).Name; Shot 'verejtjet'; if ($k -notmatch '(\d+)') { throw $k }; $n = [int]$Matches[1]
  $para = @(Els '^Shkalla SHK\d+: ' 'Text').Count; if ($para -ne [Math]::Min(3, $n)) { throw "të mbyllura: $para rreshta, priteshin 3" }
  [void](Click '^Shfaqi të gjitha' 'Button' 5); Start-Sleep -Milliseconds 500; $pas = @(Els '^Shkalla SHK\d+: ' 'Text').Count; Shot 'verejtjet_te_gjitha'; if ($pas -ne $n) { throw "të hapura: $pas nga $n" }
  [void](Click '^Shfaq më pak$' 'Button' 5); Start-Sleep -Milliseconds 500; $m = @(Els '^Shkalla SHK\d+: ' 'Text').Count; if ($m -ne $para) { throw "pas mbylljes: $m" }; "$k · $para → $pas → $m · $t"
}
Step 'shkallët: demo të gjitha llojet' { $t = Main-Status '^Gati:' 5; [void](Click '^Hap armimin$' 'Button'); [void](Arm); Settle 90; NoBox; "$t · $(Skeda 'shkallet' '^SHKALLËT · ' 'llojet')" }
Step 'shkallët: rreshti i dytë' { Tjetri 'llojet' }
}

# --------------------------------------------------------------- plani i strukturave
if ((Pjesa 'plani') -or (Pjesa 'plani2') -or (Pjesa 'plani3') -or (Pjesa 'fillimi')) {
function Pln { Win 'Plani i strukturave$' 10 }
function Stat { (ById 'gjendja').Current.Name }
function HapPlanin { [void](Demo '^Plan i plotë'); [void](Click '^Hap planin$' 'Button'); [void](Pln); Settle 90; NoBox; Kerko 'C/2'; "$(PTxt '^KATET ·') · $(PTxt '^K\d+ C/2$') · $(Harta)" }
function MbyllPlanin {
  if ((Ndryshime) -ne 0) { throw "mbetën $(Ndryshime) ndryshime" }; CloseWin (Pln); if (Box '' 2) { throw 'pyeti para mbylljes pa pasur ndryshime' }
  if (@(Tops | Where-Object { $_.Current.Name -match 'Plani i strukturave$' }).Count) { throw 'dritarja nuk u mbyll' }; 'u mbyll'
}
function PTxt([string]$rx, [int]$sec = 10) { (Get-One $rx 'Text' $sec (Pln)).Name }
function Cxy { $t = (ById 'koordinatat').Current.Name; if ($t -notmatch '^X (-?[\d.]+) · Y (-?[\d.]+)') { throw "koordinatat: '$t'" }; $i = [Globalization.CultureInfo]::InvariantCulture; [double]::Parse($Matches[1], $i), [double]::Parse($Matches[2], $i) }
# shkalla e pamjes: dy pika të ekranit dhe koordinatat që tregon programi; pastaj Px x y (cm) = pika në ekran
function Harta { $b = (ById 'plani').Current.BoundingRectangle; $x1 = [int]($b.X + $b.Width * 0.3); $y1 = [int]($b.Y + $b.Height * 0.3); $x2 = [int]($b.X + $b.Width * 0.7); $y2 = [int]($b.Y + $b.Height * 0.7)
  [Inp]::Move($x1, $y1); Start-Sleep -Milliseconds 150; $p1 = Cxy; [Inp]::Move($x2, $y2); Start-Sleep -Milliseconds 150; $p2 = Cxy
  $script:m = [pscustomobject]@{ x1 = $x1; y1 = $y1; a = $p1[0]; b = $p1[1]; kx = ($x2 - $x1) / ($p2[0] - $p1[0]); ky = ($y2 - $y1) / ($p2[1] - $p1[1]) }; "1 cm = $([math]::Round($script:m.kx, 3)) px" }
function Px([double]$x, [double]$y) { [int][math]::Round($script:m.x1 + ($x - $script:m.a) * $script:m.kx), [int][math]::Round($script:m.y1 + ($y - $script:m.b) * $script:m.ky) }
function Kliko([double]$x, [double]$y) { $q = Px $x $y; [Inp]::Click($q[0], $q[1]); Start-Sleep -Milliseconds 250 }
# numri i ndryshimeve lexohet te shiriti i gjendjes: lista vetë është nën galeri sa kohë që një mjet është i ndezur
function Ndryshime { $t = (ById 'gjendja').Current.ItemStatus; if ($t -match '^(\d+) ndryshime') { [int]$Matches[1] } else { throw "numri i ndryshimeve: '$t'" } }
function Kerko([string]$q) { $e = (ById 'kerko').Current.BoundingRectangle; [Inp]::Click([int]($e.X + 60), [int]($e.Y + $e.Height / 2)); Keys '^a'; Keys $q; Start-Sleep -Milliseconds 500; Keys '{ENTER}'; Keys '^f'; Keys '{ESC}'; Settle 90; NoBox }

}
function KId([string]$id, $w = $null) { if (-not $w) { $w = Pln }; $b = (ById $id $w).Current.BoundingRectangle; [Inp]::Click([int]($b.X + $b.Width / 2), [int]($b.Y + $b.Height / 2)); Start-Sleep -Milliseconds 400 }
if (Pjesa 'fillimi') {
# një objekt nga fillimi, pa Revit dhe pa MIDAS: akset, katet, kolonat, trarët, soleta, ruajtja, rihapja
$nga0 = "$env:TEMP\prova fillimi\NgaZero.vaeku"; [void](New-Item -ItemType Directory -Force (Split-Path $nga0)); if (Test-Path $nga0) { Remove-Item $nga0 }
Step 'nga zero: projekti bosh hapet te akset dhe katet' {
  Front (Win $Kryesorja); KId 'projektIRi' (Win $Kryesorja); [void](Win 'Plani i strukturave$' 60); Settle 90; NoBox; Shot 'zero_bosh'; Dump 'zero'
  $a = (ById 'hapesirat0').Current.Name; KId 'hapesirat0'; Keys '^a'; Keys '6 5.5 5 6{ENTER}'; Settle 60; NoBox; $n = Ndryshime; Shot 'zero_akset'; if ($n -ne 1) { throw "akset: $n ndryshime · $(Stat)" }
  $h = (ById 'kati1Lartesia').Current.BoundingRectangle; [Inp]::Click([int]($h.X + $h.Width / 2), [int]($h.Y + $h.Height / 2)); Keys '^a'; Keys '3.60{ENTER}'; Settle 60; NoBox; $m = Ndryshime; Shot 'zero_katet'; if ($m -ne 2) { throw "lartësia: $m ndryshime · $(Stat)" }; "$n → $m · $(Stat)"
}
Step 'nga zero: kolona dhe trarë mbi akse' {
  KId 'vazhdoVizato'; Settle 30; [void](Click '^Gjithë plani$' 'Button' 5 (Pln)); Start-Sleep 1; [void](Harta); $n = Ndryshime
  foreach ($y in 0, 550) { foreach ($x in 0, 600, 1150) { Kliko $x $y } }; Settle 90; NoBox; $k = Ndryshime; Shot 'zero_kolonat'; if ($k -ne $n + 6) { throw "kolonat: $k, para $n · $(Stat)" }
  [void](Click '^\+ Tra$' 'Button' 5 (Pln)); foreach ($y in 0, 550) { Kliko 0 $y; Kliko 1150 $y }; Settle 90; $t = Stat; foreach ($x in 0, 600, 1150) { Kliko $x 0; Kliko $x 550 }; Settle 90; NoBox; $b = Ndryshime; Shot 'zero_traret'
  if ($b -ne $k + 5 -or $t -notmatch '^\+ tra .*2 pjesë') { throw "trarët: $b, para $k · $t" }; "$k · $b · $t"
}
Step 'nga zero: soleta, ruajtja dhe skedat e armimit' {
  # me një klikim brenda fushës, pastaj gjithë kati; të dyja kthehen mbrapsht
  $n = Ndryshime; [void](Click '^\+ Soletë$' 'Button' 5 (Pln)); KId 'formaFusha'; Kliko 300 275; $t = Stat; Settle 90; NoBox; Shot 'zero_fusha'; if ((Ndryshime) -ne $n + 1 -or $t -notmatch '^\+ soletë me një klikim') { throw "fusha: $(Ndryshime), para $n · $t" }
  KId 'formaFusha'; Kliko 300 275; $w = Stat; Shot 'zero_fusha_pse'; if ($w -notmatch '^Soleta: kjo fushë e ka soletën' -or (Ndryshime) -ne $n + 1) { throw "arsyeja e klikimit: $w" }
  Keys '^z'; Settle 90; KId 'formaKati'; Kliko 300 275; $t = Stat; Settle 90; NoBox; Shot 'zero_gjithe_kati'; if ((Ndryshime) -ne $n + 1 -or $t -notmatch '^\+ soleta e gjithë katit') { throw "gjithë kati: $(Ndryshime), para $n · $t" }
  Keys '^z'; Settle 90; if ((Ndryshime) -ne $n) { throw "zbrapsja: $(Ndryshime), para $n" }
  KId 'formaDrejt'; Kliko 0 0; Kliko 1150 550; $t = Stat; Settle 90; NoBox; if ((Ndryshime) -ne $n + 1 -or $t -notmatch '^\+ soletë') { throw "soleta: $(Ndryshime), para $n · $t" }
  Keys '{ESC}'; Keys '{ESC}'; Keys '^s'; Settle 120; $u = Stat; NoBox; Shot 'zero_ruajtur'; if ($u -notmatch '^U ruajt') { throw $u }
  KId 'skeda_traret'; [void](Arm); Settle 90; NoBox; [void](Txt 'pa forca nga analiza'); $v = Txt '^KALON \d'; Shot 'zero_armimi'; CloseWin (Arm); NoBox; "$t · $v"
}
Step 'nga zero: ngarkesat – dyqan, mur ndarës, ruajtja' {
  $n = Ndryshime; KId 'ngarkesat'; Settle 30; Kliko 300 200; [void](PTxt '^Fusha e zgjedhur$'); [void](Click '^dyqan 4' 'Button' 5 (Pln)); $t = Stat; Settle 90; NoBox; if ((Ndryshime) -ne $n + 1 -or $t -notmatch 'Dyqan') { throw "përdorimi: $(Ndryshime), para $n · $t" }
  KId 'ngarkesaMuri'; Kliko 880 30; Kliko 880 520; $u = Stat; Settle 90; NoBox; if ((Ndryshime) -ne $n + 2 -or $u -notmatch '^\+ mur .*kN/m') { throw "muri: $(Ndryshime), para $n · $u" }; Shot 'zero_ngarkesat'
  Keys '{ESC}'; Keys '{ESC}'; Keys '{ESC}'; Keys '^s'; Settle 120; $s = Stat; NoBox; if ($s -notmatch '^U ruajt') { throw $s }; "$t · $u"
}
Step 'nga zero: lidhjet analitike dhe MIDAS pa çelës' {
  [void](Click '^Hapi 4' 'Button' 5 (Pln)); Settle 120; NoBox; $a = PTxt '^Çdo element lidhet'; [void](PTxt '^RREGULLAT E LIDHJES$'); [void](ById 'pamjaAnalitik'); $k = PTxt '^Trarët te kolonat'; Shot 'zero_lidhjet'
  KId 'vazhdoMidas'; Settle 120; NoBox; [void](PTxt '^SIZMIKA'); [void](PTxt '^Para dërgimit$'); $m = PTxt '^(mungon çelësi|nuk është i lidhur)'; if ((ById 'midasDergo').Current.IsEnabled) { throw 'dërgimi është i hapur pa MIDAS' }; Shot 'zero_midas'; Dump 'zero_midas'
  [void](Click '^Hapi 2' 'Button' 5 (Pln)); Settle 60; NoBox; [void](Harta); "$a · $k · $m"
}
Step 'nga zero: rezultatet para se të dërgohet modeli' {
  [void](Click '^Hapi 6' 'Button' 5 (Pln)); Settle 120; NoBox; $a = PTxt '^Forcat nga MIDAS$'; $b = PTxt '^Projekti nuk është dërguar ende te MIDAS'; [void](ById 'rezShfrytezimi'); if ((ById 'rezMy').Current.IsEnabled) { throw 'momentet janë të hapura pa forca' }; Shot 'zero_rezultatet'
  KId 'rezDergo'; Settle 60; NoBox; $c = PTxt '^Para dërgimit$'; [void](Click '^Hapi 2' 'Button' 5 (Pln)); Settle 60; NoBox; [void](Harta); "$a · $c"
}
Step 'nga zero: skedari .vaeku rihapet i plotë' {
  CloseWin (Pln); NoBox; $w = Win $Kryesorja; Front $w; Keys '^s'; SaveAs $nga0; $t = Main-Status '^(U ruajt te|GABIM|Ruajtja u anulua)' 60; NoBox; if (-not (Test-Path $nga0)) { throw $t }
  Keys '^o'; [void](Win '^Hap projektin$' 15); Start-Sleep -Milliseconds 700; Keys '^a'; Paste $nga0; Keys '{ENTER}'; $g = Main-Status '^(Gati:|GABIM)' 60; Settle; if ($g -match '^GABIM') { throw $g }
  [void](Click '^Hap planin$' 'Button'); [void](Pln); Settle 90; NoBox; $k = PTxt '^KATET · '; KId 'ngarkesat'; Settle 30; $d = PTxt '^Dyqan$'; Shot 'zero_rihapur'; CloseWin (Pln); NoBox; "$t · $g · $k · $d"
}
}
if (Pjesa 'plani') {
Step 'plani: hapja' {
  [void](Demo '^Plan i plotë'); Shot 'plani_ballina'
  [void](Click '^Hap planin$' 'Button'); [void](Pln); Settle 90; NoBox; Dump 'plani'; "$(PTxt '^KATET ·') · $(PTxt '^K-SP-')"
}
Step 'plani: kërkimi C/2' { Kerko 'C/2'; $t = PTxt '^K\d+ C/2$'; "$t · $(PTxt '^kolonë ') · $(Harta)" }
Step 'plani: 20 cm djathtas me tastierë' {
  $q = Px 500 1000; [Inp]::Click($q[0], $q[1]); Start-Sleep -Milliseconds 300; $r = Px 560 1003; [Inp]::Move($r[0], $r[1]); Start-Sleep -Milliseconds 300; Keys '20'; Start-Sleep -Milliseconds 300; Shot 'plani_distanca'; Keys '{ENTER}'; $t = Stat; Settle 90; NoBox
  if ((Ndryshime) -ne 1) { throw "ndryshimet: $(Ndryshime) · $t" }; $t
}
Step 'plani: Ctrl+Z dhe Ctrl+Y' { Keys '^z'; Settle 90; $a = Ndryshime; Keys '^y'; Settle 90; $b = Ndryshime; NoBox; if ($a -ne 0 -or $b -ne 1) { throw "pas Ctrl+Z $a, pas Ctrl+Y $b" }; 'zbrapset dhe përsëritet' }
Step 'plani: betoni i kolonës C35/45' {
  $b = (ById 'betoniElementit').Current.BoundingRectangle; Pick ([pscustomobject]@{ L = $b.X; W = $b.Width; T = $b.Y; H = $b.Height; Y = [int]($b.Y + $b.Height / 2) }) '^C35/45$'; Settle 90; NoBox
  if ((Ndryshime) -ne 2) { throw "ndryshimet: $(Ndryshime) · $(Stat)" }; $t = PTxt '^Projekti ka C'; Shot 'plani_betoni'; Keys '^z'; Settle 90; NoBox; if ((Ndryshime) -ne 1) { throw "pas Ctrl+Z: $(Ndryshime)" }; "C35/45 · $t"
}
Step 'plani: zvarritja me maus dhe F8' {
  Kliko 520 1000; $q = Px 520 1000; $r = Px 580 1012; [Inp]::Drag($q[0], $q[1], $r[0], $r[1]); $t = Stat; Settle 90; NoBox; if ((Ndryshime) -ne 2) { throw "ndryshimet: $(Ndryshime) · $t" }
  Keys '^z'; Settle 90; Keys '{F8}'; Start-Sleep -Milliseconds 300; Shot 'plani_pa_orto'; Keys '{F8}'; "$t"
}
Step 'plani: diametri 30 te paneli dhe kontrolli' {
  # kolona C/2 është e rrumbullakët: paneli ka vetëm diametrin
  $e = (ById 'sekB').Current.BoundingRectangle; [Inp]::Click([int]($e.X + 20), [int]($e.Y + 12)); Keys '^a'; Keys '30{ENTER}'; $t = Stat; Settle 90; NoBox
  [void](Click '^Kontrolli$' 'Button' 5 (Pln)); Settle 90; $n = Ndryshime; "$n ndryshime · $t · $(PTxt '^KONTROLLI · ')"
}
Step 'plani: zmadhimi sipas analizës' {
  $k = @(Els '^Kontrolli$' 'Button' (Pln) | Sort-Object L)[-1]; [Inp]::Click($k.X, $k.Y); Settle 90; NoBox; $v = PTxt '^[✓✗] '; Shot 'plani_nuk_kalon'
  if ($v -match '^✗') { [void](Click '^Zmadho në ' 'Button' 20 (Pln)); $t = Stat; Settle 90; NoBox; "$v → $t → $(PTxt '^[✓✗] ')" } else { $v }
  [void](Click '^Normale$' 'Button' 5 (Pln)); Settle 60
}
Step 'plani: çarje 80 x 60 në soletë' {
  $n = Ndryshime; [void](Click '^Gjithë plani$' 'Button' 5 (Pln)); Start-Sleep 1; [void](Harta); [void](Click '^Çarje$' 'Button' 5 (Pln)); Kliko 1850 250; $r = Px 1950 330; [Inp]::Move($r[0], $r[1]); Keys '80{TAB}60'; Start-Sleep -Milliseconds 300; Shot 'plani_carja'; Keys '{ENTER}'; $t = Stat; Settle 90; NoBox
  Keys '{ESC}'; if ((Ndryshime) -ne $n + 1) { throw "ndryshimet: $(Ndryshime), para $n · $t" }; $t
}
Step 'plani: tra i ri me dy klikime' {
  $n = Ndryshime; [void](Click '^\+ Tra$' 'Button' 5 (Pln)); Kliko 2400 0; Kliko 2400 550; $t = Stat; Settle 90; NoBox; Keys '{ESC}'; Keys '{ESC}'; if ((Ndryshime) -ne $n + 1) { throw "ndryshimet: $(Ndryshime), para $n · $t" }; $t
}
Step 'plani: soleta me traveta dhe tullë' {
  $n = Ndryshime; Kliko 1320 1320; $s = PTxt '^soletë h='; if (-not @(Els '^Lloji i soletës$' 'Text' (Pln)).Count) { [void](Click '^Gjeometria$' 'Button' 5 (Pln)) }; $q = (ById 'llojiSoletes').Current.BoundingRectangle; Pick ([pscustomobject]@{ L = $q.X; W = $q.Width; Y = [int]($q.Y + $q.Height / 2) }) '^Traveta të kryqëzuara' ; $t = Stat; Settle 90; NoBox; [void](Click '^Tullë$' 'Button' 5 (Pln)); Settle 90; NoBox; Shot 'plani_traveta'
  if ((Ndryshime) -le $n) { throw "ndryshimet nuk u shtuan · $s · $t" }; "$s → $(PTxt '^soletë h=') · $(PTxt '^Hapi i travetave')"
}
Step 'plani: shënimet, zvarritja e një etikete' {
  # Esc në fund edhe kur hapi dështon: mënyra "Shënimet" e hapur do të prishte hapat pasues
  try {
  [void](Click '^Shënimet$' 'Button' 5 (Pln)); Start-Sleep 1; Kerko 'B/5'; [void](Harta); $c = Px 2150 550; $ok = $false
  foreach ($d in (40, -40), (45, -30), (40, 40), (-60, 40), (30, -50), (60, -60), (0, -50), (-50, -40)) { $q = ($c[0] + $d[0]), ($c[1] + $d[1]); [Inp]::Click($q[0], $q[1]); Start-Sleep -Milliseconds 400; if (@(Els '^Shënimi i zgjedhur$' 'Text' (Pln)).Count) { $ok = $true; break } }
  if (-not $ok) { throw 'asnjë shënim nën maus' }; [Inp]::Drag($q[0], $q[1], $q[0] + 60, $q[1] - 40); Settle 60; NoBox; $z = @(Els ' mm$' 'Text' (Pln))[0]
  [void](Click '^A\+$' 'Button' 5 (Pln)); Settle 60; "zhvendosja $($z.Name)"
  } finally { Keys '{ESC}'; Keys '{ESC}'; Start-Sleep 1 }
}
Step 'plani: fleta dhe 3D' {
  [void](Click '^Fleta$' 'Button' 5 (Pln)); Settle 90; NoBox; Shot 'plani_fleta'; [void](Click '^3D$' 'Button' 5 (Pln)); Settle 90; NoBox; $t = Stat; $b = (ById 'gjendja').Current.BoundingRectangle; $w = (Pln).Current.BoundingRectangle; $x = [int]($w.X + $w.Width / 2); $y = [int]($w.Y + $w.Height / 2)
  [Inp]::Drag($x, $y, $x + 150, $y - 60); Start-Sleep 1; NoBox; Shot 'plani_3D'; $b = @(Els '^Plani$' 'Button' (Pln) | Sort-Object T)[-1]; [Inp]::Click($b.X, $b.Y); Settle 60; $t
}
Step 'plani: trau me një vijë ndahet te muret, pastaj kopjo në kate' {
  function KK([string]$id, $w) { $b = (ById $id $w).Current.BoundingRectangle; [Inp]::Click([int]($b.X + $b.Width / 2), [int]($b.Y + $b.Height / 2)); Start-Sleep -Milliseconds 400 }
  $n = Ndryshime; [void](Click '^Gjithë plani$' 'Button' 5 (Pln)); Start-Sleep 1; [void](Harta); [void](Click '^\+ Tra$' 'Button' 5 (Pln)); Kliko 500 700; $r = Px 1600 700; [Inp]::Move($r[0], $r[1]); Start-Sleep -Milliseconds 400; Shot 'plani_nje_vije'; Kliko 1600 700; $t = Stat; Settle 90; NoBox; Keys '{ESC}'; Keys '{ESC}'
  if ($t -notmatch '3 pjesë') { throw $t }; if ((Ndryshime) -ne $n + 1) { throw "ndryshimet: $(Ndryshime), para $n · $t" }
  Kliko 750 700; [void](PTxt '^tra ' 5); KK 'kopjoNeKate' (Pln); $w = Win ' Kopjo në kate$' 15; KK 'kopjo_siper' $w; Shot 'plani_kopjo_kate'; KK 'kopjo_ok' $w; Settle 120; NoBox; $u = Stat; if ((Ndryshime) -ne $n + 2) { throw "ndryshimet: $(Ndryshime), para $n · $u" }
  Keys '^z'; Settle 90; Keys '^z'; Settle 90; NoBox; if ((Ndryshime) -ne $n) { throw "pas Ctrl+Z: $(Ndryshime), para $n" }; "$t · $u"
}
Step 'plani: kafazi me katër mure, dera me dritare' {
  function KK([string]$id, $w) { $b = (ById $id $w).Current.BoundingRectangle; [Inp]::Click([int]($b.X + $b.Width / 2), [int]($b.Y + $b.Height / 2)); Start-Sleep -Milliseconds 400 }
  $n = Ndryshime; [void](Click '^Gjithë plani$' 'Button' 5 (Pln)); Start-Sleep 1; [void](Harta); [void](Click '^\+ Mur$' 'Button' 5 (Pln)); Kliko 650 150
  foreach ($h in (800, 155, 200), (845, 300, 220), (700, 365, 200), (655, 200, 220)) { $q = Px $h[0] $h[1]; [Inp]::Move($q[0], $q[1]); Start-Sleep -Milliseconds 300; Keys "$($h[2]){ENTER}"; Settle 90; NoBox }
  $t = Stat; Keys '{ESC}'; Keys '{ESC}'; if ((Ndryshime) -ne $n + 4) { throw "katër mure dhe hapja e soletave: $(Ndryshime), para $n · $t" }
  [void](Click '^\+ Hapje$' 'Button' 5 (Pln)); $q = Px 750 150; [Inp]::Move($q[0], $q[1]); Start-Sleep -Milliseconds 400; Kliko 750 150; $w = Win ' Hapja e murit$' 15; KK 'hapja_gjeresia' $w; Keys '^a'; Keys '100{TAB}'; KK 'hapja_mes' $w; Shot 'plani_hapja_murit'; KK 'hapja_ok' $w; Settle 120; NoBox; $u = Stat; Keys '{ESC}'; Keys '{ESC}'
  if ((Ndryshime) -ne $n + 5) { throw "dera: $(Ndryshime), para $n · $u" }; Shot 'plani_kafazi'
  for ($i = 0; $i -lt 5; $i++) { Keys '^z'; Settle 90; NoBox }; if ((Ndryshime) -ne $n) { throw "pas Ctrl+Z: $(Ndryshime), para $n" }; "$t · $u"
}
Step 'plani: qendra e masës dhe e ngurtësisë lëviz me murin që vizatohet' {
  function KK([string]$id) { $b = (ById $id (Pln)).Current.BoundingRectangle; [Inp]::Click([int]($b.X + [Math]::Min(8, $b.Width / 2)), [int]($b.Y + $b.Height / 2)); Start-Sleep -Milliseconds 400 }
  $n = Ndryshime; Keys '{ESC}'; $a = "$((ById 'qendraEx' (Pln)).Current.Name) · $((ById 'qendraEy' (Pln)).Current.Name)"; if ($a -notmatch '^\d+ cm · \d+ cm$') { throw "qendrat: '$a'" }
  [void](Click '^Gjithë plani$' 'Button' 5 (Pln)); Start-Sleep 1; [void](Harta); [void](Click '^\+ Mur$' 'Button' 5 (Pln)); Kliko 650 150; $q = Px 800 155; [Inp]::Move($q[0], $q[1]); $w = PTxt '^ishte ' 30; Settle 60
  $u = "$((ById 'qendraEx' (Pln)).Current.Name) · $((ById 'qendraEy' (Pln)).Current.Name)"; Shot 'plani_qendrat'; if ((Ndryshime) -ne $n) { throw "qendrat ndryshuan modelin: $(Ndryshime), para $n" }
  [Inp]::Click($q[0], $q[1]); Keys '{ESC}'; Keys '{ESC}'; Settle 90; NoBox; if ((Ndryshime) -ne $n + 1) { throw "muri: $(Ndryshime), para $n · $(Stat)" }; $v = "$((ById 'qendraEx' (Pln)).Current.Name) · $((ById 'qendraEy' (Pln)).Current.Name)"; if ($v -ne $u) { throw "gjatë vizatimit '$u', pas vendosjes '$v'" }
  Keys '^z'; Settle 90; NoBox; $b = "$((ById 'qendraEx' (Pln)).Current.Name) · $((ById 'qendraEy' (Pln)).Current.Name)"; if ($b -ne $a) { throw "pas Ctrl+Z: '$b', para '$a'" }
  KK 'qendrat'; Settle 30; if (@(Els '^Ekscentriciteti ' 'Text' (Pln) | Where-Object { -not $_.Off }).Count) { throw 'kutia e qendrave nuk u fsheh' }; KK 'qendrat'; Settle 60; NoBox; [void](PTxt '^Ekscentriciteti ' 15); "$a → $u ($w)"
}
Step 'plani: matja dhe filtri' {
  [void](Harta); [void](Click '^Mat$' 'Button' 5 (Pln)); Kliko 500 0; $q = Px 1050 0; [Inp]::Move($q[0], $q[1]); Start-Sleep -Milliseconds 400; $a = (ById 'matja').Current.Name; if ($a -notmatch '^5\.\d\d m') { throw "matja live: '$a'" }
  Kliko 1050 0; Keys '{ENTER}'; Start-Sleep -Milliseconds 400; $a = (ById 'matja').Current.Name; Shot 'plani_matja'; Keys '{ESC}'; Keys '{ESC}'; if ($a -notmatch '^5\.\d\d m') { throw "matja: '$a'" }
  [void](Click '^Filtri$' 'Button' 5 (Pln)); Settle 30; $f = PTxt '^\d+ nga \d+$'; Shot 'plani_filtri'; Keys '{ESC}'; Keys '{ESC}'; "$a · $f"
}
Step 'plani: ruajtja dhe kalimi te armimi i kolonës' {
  Keys '^s'; Settle 120; $t = Stat; NoBox; if ($t -notmatch '^U ruajt') { throw $t }
  Kerko 'C/2'; [void](Harta); $q = Px 520 1000; [Inp]::Move($q[0], $q[1]); [Inp]::Right($q[0], $q[1]); Start-Sleep -Milliseconds 600; Shot 'plani_menuja'; [void](Click '^Hap armimin \(' '' 6); [void](Arm); Settle 90; NoBox; "$t · $(Txt '^K\d+ – ')"; CloseWin (Arm)
}
Step 'plani: eksporti IFC4 dhe lista e ndryshimeve' {
  Front (Pln); Keys '{ESC}'; Keys '{ESC}'; Start-Sleep -Milliseconds 400; [void](Click '^Eksporto' 'Button' 5 (Pln)); [void](Click '^Modeli 3D: IFC4' '' 5); SaveAs "$Out\modeli.ifc"; Settle 90; $t = Stat; if (-not (Test-Path "$Out\modeli.ifc")) { throw $t }
  [void](Click '^Eksporto' 'Button' 5 (Pln)); [void](Click '^Lista e ndryshimeve' '' 5); SaveAs "$Out\ndryshimet.csv"; Start-Sleep 1; "$t · $((Get-Content "$Out\ndryshimet.csv" -Encoding UTF8).Count - 1) rreshta CSV"
}
Step 'plani: mbyllja me ndryshime të paruajtura' {
  Kerko 'C/2'; Keys '{RIGHT}'; Settle 90; CloseWin (Pln); $t = Box 'Cancel|Anulo' 6; if (-not $t) { throw 'nuk pyeti' }; Start-Sleep -Milliseconds 600; CloseWin (Pln); [void](Box '^(No|Jo|&No)$' 6); Start-Sleep 1
  if (@(Tops | Where-Object { $_.Current.Name -match 'Plani i strukturave$' }).Count) { throw 'dritarja nuk u mbyll' }; $t
}

}
# vazhdimi i planit, në makinë tjetër njëkohësisht: çdo hap nis nga demo e paprekur dhe kthehet te ajo me Ctrl+Z
if (Pjesa 'plani2') {
Step 'plani2: hapja' { HapPlanin }
Step 'plani: vija – drejtkëndësh me përmasa, pastaj bëhet kolonë' {
  function KK([string]$id) { $b = (ById $id (Pln)).Current.BoundingRectangle; [Inp]::Click([int]($b.X + [Math]::Min(8, $b.Width / 2)), [int]($b.Y + $b.Height / 2)); Start-Sleep -Milliseconds 400 }
  $n = Ndryshime; [void](Click '^Gjithë plani$' 'Button' 5 (Pln)); Start-Sleep 1; [void](Harta); [void](Click '^Vija$' 'Button' 5 (Pln)); KK 'vijaDrejt'; Kliko 800 250; $q = Px 880 310; [Inp]::Move($q[0], $q[1]); Start-Sleep -Milliseconds 400; Shot 'plani_vija'
  Keys '60{TAB}40{ENTER}'; Settle 30; $t = Stat; if ($t -notmatch 'drejtkëndësh 60×40 cm') { throw "vija: $t" }; if ((Ndryshime) -ne $n) { throw "vija nuk është ndryshim i modelit: $(Ndryshime), para $n" }
  Keys '{ESC}'; Keys '{ESC}'; Kliko 815 250; KK 'vijaKolone'; Settle 90; NoBox; $u = Stat; Shot 'plani_vija_kolone'; if ((Ndryshime) -ne $n + 1 -or $u -notmatch 'K 60x40') { throw "kolona nga vija: $(Ndryshime), para $n · $u" }
  Keys '^z'; Settle 90; Keys '^z'; Settle 30; NoBox; if ((Ndryshime) -ne $n) { throw "pas Ctrl+Z: $(Ndryshime), para $n" }; "$t · $u"
}
Step 'plani: shkalla – U në kuti, këndi 90° dhe sheshpushimi me hark' {
  function KK([string]$id) { $b = (ById $id (Pln)).Current.BoundingRectangle; [Inp]::Click([int]($b.X + [Math]::Min(8, $b.Width / 2)), [int]($b.Y + $b.Height / 2)); Start-Sleep -Milliseconds 400 }
  $n = Ndryshime; [void](Click '^Gjithë plani$' 'Button' 5 (Pln)); Start-Sleep 1; [void](Harta); [void](Click '^\+ Shkallë$' 'Button' 5 (Pln)); Kliko 1645 1040; $q = Px 1900 1520; [Inp]::Move($q[0], $q[1]); Start-Sleep -Milliseconds 500; Shot 'plani_shkalla'
  Kliko 1900 1520; $t = Stat; Settle 120; NoBox; Keys '{ESC}'; Keys '{ESC}'; if ((Ndryshime) -ne $n + 1 -or $t -notmatch '^\+ shkallë SHK\d+ U') { throw "shkalla: $(Ndryshime), para $n · $t" }
  Kliko 1710 1250; Settle 30; KK 'shkKendi'; Keys '^a'; Keys '90{ENTER}'; $u = Stat; Settle 120; NoBox; if ((Ndryshime) -ne $n + 2 -or $u -notmatch 'këndi mes krahëve 90°') { throw "këndi: $(Ndryshime), para $n · $u" }
  KK 'pushHark'; $v = Stat; Settle 120; NoBox; Shot 'plani_shkalla_hark'; if ((Ndryshime) -ne $n + 3 -or $v -notmatch 'me hark') { throw "harku: $(Ndryshime), para $n · $v" }
  Keys '{ESC}'; foreach ($i in 1, 2, 3) { Keys '^z'; Settle 90 }; NoBox; if ((Ndryshime) -ne $n) { throw "pas Ctrl+Z: $(Ndryshime), para $n" }; "$t · $u · $v"
}
Step 'plani: rampa e drejtë me dy klikime' {
  function KK([string]$id) { $b = (ById $id (Pln)).Current.BoundingRectangle; [Inp]::Click([int]($b.X + [Math]::Min(8, $b.Width / 2)), [int]($b.Y + $b.Height / 2)); Start-Sleep -Milliseconds 400 }
  $n = Ndryshime; [void](Click '^Gjithë plani$' 'Button' 5 (Pln)); Start-Sleep 1; [void](Harta); [void](Click '^\+ Rampë$' 'Button' 5 (Pln)); KK 'rampaDrejt'; Kliko -330 2000; $q = Px -330 100; [Inp]::Move($q[0], $q[1]); Start-Sleep -Milliseconds 700; Shot 'plani_rampa'
  Kliko -330 100; $t = Stat; Settle 120; NoBox; Keys '{ESC}'; Keys '{ESC}'; Shot 'plani_rampa_pas'; if ((Ndryshime) -ne $n + 1 -or $t -notmatch '^\+ rampë \d') { throw "rampa: $(Ndryshime), para $n · $t" }
  Keys '^z'; Settle 120; NoBox; if ((Ndryshime) -ne $n) { throw "pas Ctrl+Z: $(Ndryshime), para $n" }; $t
}
Step 'plani: pishina me dy cepa, pastaj thellësia te paneli dhe Ctrl+Z' {
  function KK([string]$id) { $b = (ById $id (Pln)).Current.BoundingRectangle; [Inp]::Click([int]($b.X + [Math]::Min(8, $b.Width / 2)), [int]($b.Y + $b.Height / 2)); Start-Sleep -Milliseconds 400 }
  $n = Ndryshime; [void](Click '^Gjithë plani$' 'Button' 5 (Pln)); Start-Sleep 1; [void](Harta); [void](Click '^\+ Pishinë$' 'Button' 5 (Pln)); KK 'pishinaKatror'; Kliko 1500 300; $q = Px 2100 700; [Inp]::Move($q[0], $q[1]); Start-Sleep -Milliseconds 700; Shot 'plani_pishina'
  Kliko 2100 700; $t = Stat; Settle 120; NoBox; if ((Ndryshime) -ne $n + 1 -or $t -notmatch '^\+ pishinë \d') { throw "pishina: $(Ndryshime), para $n · $t" }
  Keys '{ESC}'; Keys '{ESC}'; Kliko 1800 500; KK 'pishinaThellesia'; Keys '^a'; Keys '180{ENTER}'; Settle 120; NoBox; $v = (ById 'pishinaThellesia' (Pln)).GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value; Shot 'plani_pishina_pas'
  if ((Ndryshime) -ne $n + 2 -or $v -notmatch '^180') { throw "thellësia: $v · $(Ndryshime), para $n · $(Stat)" }
  Keys '{ESC}'; foreach ($i in 1, 2) { Keys '^z'; Settle 120; NoBox }; if ((Ndryshime) -ne $n) { throw "pas Ctrl+Z: $(Ndryshime), para $n" }; $t
}
Step 'plani: gropa e ashensorit brenda kafazit, thellësia te paneli dhe Ctrl+Z' {
  function KK([string]$id) { $b = (ById $id (Pln)).Current.BoundingRectangle; [Inp]::Click([int]($b.X + [Math]::Min(8, $b.Width / 2)), [int]($b.Y + $b.Height / 2)); Start-Sleep -Milliseconds 400 }
  $n = Ndryshime; [void](Click '^Gjithë plani$' 'Button' 5 (Pln)); [void](Click '^\+ Radier$' 'Button' 5 (Pln)); Settle 120; NoBox; KK 'menyraGrope'; Start-Sleep 1; [void](Harta); $q = Px 1140 640; [Inp]::Move($q[0], $q[1]); Start-Sleep 3; Shot 'plani_gropa'
  Kliko 1140 640; $t = Stat; Settle 120; NoBox; if ((Ndryshime) -ne $n + 1 -or $t -notmatch '^\+ gropë ashensori \d') { throw "gropa: $(Ndryshime), para $n · $t" }
  Keys '{ESC}'; Keys '{ESC}'; Kliko 1140 640; KK 'ashThellesia'; Keys '^a'; Keys '160{ENTER}'; Settle 120; NoBox; $u = Stat; Start-Sleep 3; Shot 'plani_gropa_paneli'; if ((Ndryshime) -ne $n + 2 -or $u -notmatch '^gropa .*fundi') { throw "thellësia: $(Ndryshime), para $n · $u" }
  Keys '{ESC}'; foreach ($i in 1, 2) { Keys '^z'; Settle 120; NoBox }; if ((Ndryshime) -ne $n) { throw "pas Ctrl+Z: $(Ndryshime), para $n" }; [void](Click '^PERDHE$' 'Text' 5 (Pln)); Settle 90; NoBox; "$t · $u"
}
Step 'plani: pilotat nën radier dalin nga forca, asnjë mbi aftësinë' {
  $n = Ndryshime; Keys '{ESC}'; [void](Click '^\+ Pilotë$' 'Button' 5 (Pln)); Settle 90; NoBox; KId 'menyraRrjete'; Settle 90; NoBox; $a = PTxt '^\d+ pilota Ø\d+ nën radier'; [void](PTxt '^Pilota më e ngarkuar$'); Shot 'plani_pilotat'
  KId 'rrjetaBarabarte'; Settle 90; NoBox; $b = PTxt '^\d+ pilota Ø\d+ nën radier'; Shot 'plani_pilotat_rrjete'; KId 'rrjetaVete'; Settle 60; if ((Ndryshime) -ne $n) { throw "pilotat ndryshuan modelin pa u vendosur: $(Ndryshime), para $n" }
  Keys '{ESC}'; Keys '{ESC}'; [void](Click '^PERDHE$' 'Text' 5 (Pln)); Settle 90; NoBox; "$a · $b"
}
Step 'plani: shkrimi i lirë dhe shënimi me shigjetë te kolona' {
  $n = Ndryshime; [void](Click '^Gjithë plani$' 'Button' 5 (Pln)); Start-Sleep 1; [void](Harta); [void](Click '^Shkrim$' 'Button' 5 (Pln)); Kliko 700 230; [void](ById 'shkrimiKutia' (Pln)); Keys 'Prova 123{ENTER}'; Start-Sleep -Milliseconds 400; $t = Stat; Settle 60; NoBox
  if ($t -notmatch '^\+ shkrim "Prova 123"') { throw "shkrimi: $t" }; Keys '{ESC}'; [void](Click '^Shënim$' 'Button' 5 (Pln)); Kliko 500 0; Kliko 760 330; [void](ById 'shkrimiKutia' (Pln)); Keys 'Kolona 1{ENTER}'; Start-Sleep -Milliseconds 400; $u = Stat; Settle 60; NoBox; Shot 'plani_shkrimi'
  if ($u -notmatch '^\+ shënim "Kolona 1"') { throw "shënimi: $u" }; if ((Ndryshime) -ne $n) { throw "shkrimet ndryshuan modelin: $(Ndryshime), para $n" }
  Keys '{ESC}'; Keys '{ESC}'; Keys '^z'; Settle 60; Keys '^z'; Settle 60; NoBox; if ((Ndryshime) -ne $n) { throw "pas Ctrl+Z: $(Ndryshime), para $n" }; "$t · $u"
}
Step 'plani: lidhjet analitike – shtresa dhe karta e kolonës' {
  function KK([string]$id) { $b = (ById $id (Pln)).Current.BoundingRectangle; [Inp]::Click([int]($b.X + [Math]::Min(8, $b.Width / 2)), [int]($b.Y + $b.Height / 2)); Start-Sleep -Milliseconds 400 }
  $n = Ndryshime; Keys '{ESC}'; KK 'lidhjet'; Settle 30; NoBox; $s = PTxt '^\d+ direkt'; Shot 'plani_lidhjet_kati'; if (-not $s) { throw 'përmbledhja e lidhjeve mungon' }
  Kerko 'C/2'; Settle 30; NoBox; $k = PTxt '^Lidhja analitike$'; $d = PTxt '^(direkt|e ngurtë)'; Shot 'plani_lidhjet'; if (-not $k -or -not $d) { throw "karta: '$k' · '$d'" }
  KK 'lidhjet'; Keys '{ESC}'; Settle 30; NoBox; if ((Ndryshime) -ne $n) { throw "lidhjet ndryshuan modelin: $(Ndryshime), para $n" }; "$s · $d"
}
Step 'plani: gërmimi – pilota të kafshuara, uji, fleta K-GR dhe Ctrl+Z' {
  function KK([string]$id) { $b = (ById $id (Pln)).Current.BoundingRectangle; [Inp]::Click([int]($b.X + [Math]::Min(8, $b.Width / 2)), [int]($b.Y + $b.Height / 2)); Start-Sleep -Milliseconds 400 }
  $n = Ndryshime; Keys '{ESC}'; [void](Click '^Gërmim$' 'Button' 5 (Pln)); Settle 30; KK 'gropaKrijo'; Settle 90; NoBox; $t = Stat; $a = PTxt '^\d+ m² · '; Shot 'plani_gropa'; if ($t -notmatch '^\+ GROPA 1' -or -not $a) { throw "gropa: $t · $a" }
  KK 'gropaSecant'; Settle 90; NoBox; $u = Stat; $c = @(Els '^Kafshimi në fund$' 'Text' (Pln)).Count; Shot 'plani_gropa_pilotat'; if (-not $c) { throw "kontrolli i kafshimit mungon: $u" }
  [void](Click '^Fleta$' 'Button' 5 (Pln)); Settle 90; NoBox; $f = PTxt '^K-GR-01 · GROPA 1'; Shot 'plani_gropa_fleta'
  # fletët e bazës: detajet e mbrojtjes (një detaj lëvizet me maus, Ctrl+Z e kthen) dhe piketimi
  function Baza { (ById 'bazaFleta' (Pln)).Current.HelpText }
  KK 'baza_K-GR-03'; [void](Until { (Baza) -match '^K-GR-03 .* blloqe \d+$' } 60 'fleta e detajeve'); Settle 60; NoBox; $d = PTxt '^K-GR-03 · Detajet e mbrojtjes'; Shot 'plani_gropa_detajet'; if (-not $d) { throw "detajet e gropës: $(Baza)" }
  $r = (ById 'bazaFleta' (Pln)).Current.BoundingRectangle; [Inp]::Drag([int]($r.X + $r.Width * 0.24), [int]($r.Y + $r.Height * 0.18), [int]($r.X + $r.Width * 0.34), [int]($r.Y + $r.Height * 0.26)); Settle 60; NoBox; $m = Stat; Shot 'plani_gropa_detaji'; if ($m -notmatch 'u zhvendos.*Ctrl\+Z') { throw "detaji me maus: $m" }
  Keys '^z'; Settle 60; NoBox; if ((Stat) -notmatch '^U kthye ndryshimi i fundit i fletës') { throw "Ctrl+Z te detajet: $(Stat)" }
  KK 'baza_K-KP-01'; [void](Until { (Baza) -match '^K-KP-01 ' } 60 'fleta e piketimit'); Settle 60; NoBox; $k = PTxt '^K-KP-01 · Piketimi i bazës'; Shot 'plani_piketimi'; if (-not $k) { throw "piketimi: $(Baza)" }
  $b = @(Els '^Plani$' 'Button' (Pln) | Sort-Object T)[-1]; [Inp]::Click($b.X, $b.Y); Settle 60; if (-not $f) { throw 'fleta K-GR-01 nuk doli' }
  Keys '^z'; Settle 60; Keys '^z'; Settle 60; NoBox; if (@(Els '^GROPA 1$' 'Text' (Pln)).Count) { throw 'gropa mbeti pas Ctrl+Z' }; if ((Ndryshime) -ne $n) { throw "gropa ndryshoi modelin: $(Ndryshime), para $n" }; "$t · $u · $f · $d · $k"
}
Step 'plani: konsoli nga skaji, pastaj skaji bëhet hark' {
  $n = Ndryshime; [void](Click '^Gjithë plani$' 'Button' 5 (Pln)); Start-Sleep 1; [void](Harta); [void](Click '^\+ Soletë$' 'Button' 5 (Pln)); $b = (ById 'formaKonsol').Current.BoundingRectangle; [Inp]::Click([int]($b.X + 8), [int]($b.Y + $b.Height / 2)); Start-Sleep -Milliseconds 400
  $q = Px -20 775; [Inp]::Move($q[0], $q[1]); Start-Sleep -Milliseconds 400; Shot 'plani_konsoli'; Kliko -20 775; $t = Stat; Settle 90; NoBox; Keys '{ESC}'; Keys '{ESC}'; if ((Ndryshime) -ne $n + 1 -or $t -notmatch '^\+ konsol 150 cm') { throw "konsoli: $(Ndryshime), para $n · $t" }
  [void](Click '^Gjithë plani$' 'Button' 5 (Pln)); Start-Sleep 1; [void](Harta); Kliko -100 500; Settle 30; Kliko -170 775; Keys '{TAB}{TAB}'; $q = Px -260 775; [Inp]::Move($q[0], $q[1]); Start-Sleep -Milliseconds 400; Shot 'plani_harku'; Keys '1200{ENTER}'; $u = Stat; Settle 90; NoBox
  if ((Ndryshime) -ne $n + 2 -or $u -notmatch 'hark R 1200 cm') { throw "harku: $(Ndryshime), para $n · $u" }; Shot 'plani_harku_pas'; Keys '{ESC}'; Keys '^z'; Settle 90; Keys '^z'; Settle 90; NoBox; if ((Ndryshime) -ne $n) { throw "pas Ctrl+Z: $(Ndryshime), para $n" }; "$t · $u"
}
Step 'plani: maja e kolonës 15 cm më poshtë' {
  $n = Ndryshime; Kerko 'C/2'; $e = (ById 'majaZbr').Current.BoundingRectangle; [Inp]::Click([int]($e.X + 20), [int]($e.Y + 12)); Keys '^a'; Keys '-15{ENTER}'; $t = Stat; Settle 90; NoBox; Shot 'plani_lartesia'
  if ((Ndryshime) -ne $n + 1) { throw "ndryshimet: $(Ndryshime), para $n · $t" }; Keys '^z'; Settle 90; NoBox; if ((Ndryshime) -ne $n) { throw "pas Ctrl+Z: $(Ndryshime)" }; $t
}
Step 'plani: Katet – kat i ri, lartësia dhe Ctrl+Z' {
  function KK([string]$id, $w) { $b = (ById $id $w).Current.BoundingRectangle; [Inp]::Click([int]($b.X + $b.Width / 2), [int]($b.Y + $b.Height / 2)); Start-Sleep -Milliseconds 400 }
  $a = PTxt '^KATET · '; if ($a -notmatch '^KATET · (\d+)') { throw $a }; $n0 = [int]$Matches[1]; $c0 = Ndryshime
  KK 'katet' (Pln); $w = Win ' Katet$' 15; Settle 60; NoBox; KK 'katet_mbi_plus' $w; Settle 60; KK 'kati_lartesia_0' $w; Keys '^a'; Keys '340{ENTER}'; Settle 60; Shot 'plani_katet'
  if (-not (ById 'katet_zbato' $w).Current.IsEnabled) { throw 'Zbato është e fikur' }; KK 'katet_zbato' $w; Settle 120; NoBox; $t = Stat; $b = PTxt '^KATET · '; Shot 'plani_katet_pas'
  if ($b -notmatch '^KATET · (\d+)' -or [int]$Matches[1] -ne $n0 + 1) { throw "$a → $b · $t" }; if ((Ndryshime) -ne $c0 + 1) { throw "ndryshimet: $(Ndryshime), para $c0" }
  Keys '^z'; Settle 120; NoBox; $z = PTxt '^KATET · '; if ($z -ne $a) { throw "pas Ctrl+Z: $z, para: $a" }; "$a → $b → $z · $t"
}
Step 'plani: Kullat – gjetja, kopja tip dhe Ctrl+Z' {
  function KK([string]$id, $w) { $b = (ById $id $w).Current.BoundingRectangle; [Inp]::Click([int]($b.X + $b.Width / 2), [int]($b.Y + $b.Height / 2)); Start-Sleep -Milliseconds 400 }
  $a = PTxt '^KATET · '; $c0 = Ndryshime
  KK 'kullat' (Pln); $w = Win ' Kullat$' 15; Settle 60; NoBox; KK 'kullat_gjej' $w; Settle 120; NoBox; KK 'kulla_tip' $w; Settle 120; NoBox; Shot 'plani_kullat'
  KK 'kullat_mbyll' $w; Settle 120; NoBox; $b = PTxt '^KATET · '; Shot 'plani_kullat_pas'; if ((Ndryshime) -ne $c0 + 2) { throw "ndryshimet: $(Ndryshime), para $c0 · $b" }
  Keys '^z'; Settle 120; Keys '^z'; Settle 120; NoBox; $z = PTxt '^KATET · '; if ($z -ne $a) { throw "pas Ctrl+Z: $z, para: $a" }; "$a → $b → $z"
}
Step 'plani2: mbyllja pa ndryshime' { MbyllPlanin }
}
# pjesa e tretë, në makinë tjetër njëkohësisht
if (Pjesa 'plani3') {
Step 'plani3: hapja' { HapPlanin }
Step 'plani: pikat analitike – nyja me numra, me maus, me Delete dhe Ctrl+Z' {
  function KK([string]$id) { $b = (ById $id (Pln)).Current.BoundingRectangle; [Inp]::Click([int]($b.X + [Math]::Min(8, $b.Width / 2)), [int]($b.Y + $b.Height / 2)); Start-Sleep -Milliseconds 400 }
  $n = Ndryshime; Keys '{ESC}'; Keys '{ESC}'; [void](Click '^Hapi 4' 'Button' 5 (Pln)); Settle 120; NoBox; $b = @(Els '^Plani$' 'Button' (Pln) | Sort-Object T)[-1]; [Inp]::Click($b.X, $b.Y); Settle 60; [void](ById 'pikatVete' (Pln)); Shot 'plani_pikat'
  Kerko 'C/2'; KK 'nyjaX'; Keys '^a'; Keys '8{ENTER}'; $t = Stat; Settle 120; NoBox; if ((Ndryshime) -ne $n + 1 -or $t -notmatch 'lidhje në një pikë|: nyja analitike ') { throw "numri: $(Ndryshime), para $n · $t" }; Shot 'plani_pikat_nyja'
  Keys '^z'; Settle 120; NoBox; if ((Ndryshime) -ne $n) { throw "pas Ctrl+Z: $(Ndryshime), para $n" }
  [void](Harta); $q = Px 500 1000; $r = Px 518 1014; [Inp]::Drag($q[0], $q[1], $r[0], $r[1]); $u = Stat; Settle 120; NoBox; if ((Ndryshime) -ne $n + 1 -or $u -notmatch 'lidhje në një pikë|: nyja analitike ') { throw "mausi: $(Ndryshime), para $n · $u" }
  Keys '{DELETE}'; $v = Stat; Settle 120; NoBox; [void](PTxt '^K\d+ C/2$'); if ((Ndryshime) -ne $n + 2) { throw "Delete: $(Ndryshime), para $n · $v" }; Shot 'plani_pikat_delete'
  Keys '^z'; Settle 120; Keys '^z'; Settle 120; Keys '{ESC}'; Keys '{ESC}'; [void](Click '^Hapi 2' 'Button' 5 (Pln)); Settle 90; NoBox; if ((Ndryshime) -ne $n) { throw "pas Ctrl+Z: $(Ndryshime), para $n" }; "$t · $u · $v"
}
Step 'plani: grupi i mureve – muret e lidhura, Ctrl+G, Ctrl+Shift+G dhe Ctrl+Z' {
  function KK([string]$id) { $b = (ById $id (Pln)).Current.BoundingRectangle; [Inp]::Click([int]($b.X + $b.Width / 2), [int]($b.Y + $b.Height / 2)); Start-Sleep -Milliseconds 400 }
  $n = Ndryshime; Keys '{ESC}'; Kerko 'MURI 1'; KK 'grupiLidhura'; $s = Stat; if ($s -notmatch '^(\d+) mure të lidhura') { throw "muret e lidhura: $s" }; Shot 'plani_grupi_para'
  Keys '^g'; Settle 120; NoBox; $t = Stat; if ((Ndryshime) -ne $n + 1 -or $t -notmatch '^KAFAZI: 4 mure armohen bashkë') { throw "Ctrl+G: $(Ndryshime), para $n · $t" }; [void](ById 'grupiEmri' (Pln)); Shot 'plani_grupi'
  Keys '^+g'; Settle 120; NoBox; $u = Stat; if ((Ndryshime) -ne $n + 2 -or $u -notmatch 'u shpërbë') { throw "Ctrl+Shift+G: $(Ndryshime), para $n · $u" }
  Keys '^z'; Settle 120; Keys '^z'; Settle 120; Keys '{ESC}'; Keys '{ESC}'; NoBox; if ((Ndryshime) -ne $n) { throw "pas Ctrl+Z: $(Ndryshime), para $n" }; "$s · $t · $u"
}
Step 'plani: fleta e punueshme – shkalla, kuota ime, Del, prerja dhe Ctrl+Z' {
  function KK([string]$id) { $b = (ById $id (Pln)).Current.BoundingRectangle; [Inp]::Click([int]($b.X + $b.Width / 2), [int]($b.Y + $b.Height / 2)); Start-Sleep -Milliseconds 400 }
  Keys '{ESC}'; [void](Click '^Fleta$' 'Button' 5 (Pln)); Settle 120; NoBox; KK 'shkalla50'; Settle 120; NoBox; $t = Stat; if ($t -notmatch '^Shkalla 1:50') { throw $t }; [void](PTxt '^K-SP-\d+ · A\d.* · 1:50$'); Shot 'fleta_shkalla'
  [void](Harta); KK 'kuote'; Kliko 500 1000; $q = Px 625 1300; [Inp]::Move($q[0], $q[1]); Start-Sleep -Milliseconds 400; [Inp]::Click($q[0], $q[1]); $u = Stat; Settle 90; NoBox; if ($u -notmatch '^\+ kuotë \d') { throw "kuota: $u" }; Shot 'fleta_kuota'
  Keys '{ESC}'; Keys '{ESC}'; Kliko 500 1300; Settle 60; Keys '{DELETE}'; $v = Stat; Settle 90; NoBox; if ($v -notmatch '^Kuota .*u fshi') { throw "Del: $v" }; Keys '{ESC}'
  KK 'fletaPrit'; Settle 60; KK 'prerjaB'; Keys '^a'; Keys '1200{TAB}'; Settle 30; Shot 'fleta_prerja'; KK 'prerjaVendos'; $x = Stat; Settle 120; NoBox; if ($x -notmatch '^Pamja u pre: 12[.,]00') { throw "prerja: $x" }; Shot 'fleta_prerja_pas'
  foreach ($i in 1..4) { Keys '^z'; Settle 120 }; NoBox; [void](PTxt '^K-SP-\d+ · A\d.* · 1:100$'); $b = @(Els '^Plani$' 'Button' (Pln) | Sort-Object T)[-1]; [Inp]::Click($b.X, $b.Y); Settle 90; NoBox; "$t · $u · $v · $x"
}
Step 'plani: Optimizo fletët – të gjitha planet në A3 dhe Ctrl+Z' {
  function KK([string]$id) { $b = (ById $id (Pln)).Current.BoundingRectangle; [Inp]::Click([int]($b.X + $b.Width / 2), [int]($b.Y + $b.Height / 2)); Start-Sleep -Milliseconds 400 }
  Keys '{ESC}'; [void](Click '^Fleta$' 'Button' 5 (Pln)); Settle 120; NoBox; $a = PTxt '^K-SP-\d+ · A\d.* · 1:\d+$'; KK 'optimizo'; Settle 30
  # kartela e hapur del e gjitha: butoni "Optimizo" mbi këmbën e panelit
  Start-Sleep 1; KK 'optimizoA3'; Start-Sleep -Milliseconds 400; Shot 'plani_optimizo'; KK 'optimizoBej'; $t = Stat; Settle 120; NoBox
  if ($t -notmatch '^Fletët: A3') { throw $t }; $c = PTxt '^K-SP-\d+ · A3.* · 1:\d+$'; Shot 'plani_optimizo_a3'; if ($c -eq $a) { throw "fleta mbeti '$a'" }
  [void](Harta); Keys '^z'; Settle 120; NoBox; $d = PTxt '^K-SP-\d+ · A\d.* · 1:\d+$'; if ($d -ne $a) { throw "pas Ctrl+Z '$d', ishte '$a'" }
  KK 'optimizo'; $b = @(Els '^Plani$' 'Button' (Pln) | Sort-Object T)[-1]; [Inp]::Click($b.X, $b.Y); Settle 90; NoBox; "$a → $c → $d"
}
Step 'plani: prerja 1-1 e objektit – gjithë katet, me armim, vetëm KATI 1, vija në cm dhe Ctrl+Z' {
  function KK([string]$id) { $b = (ById $id (Pln)).Current.BoundingRectangle; [Inp]::Click([int]($b.X + $b.Width / 2), [int]($b.Y + $b.Height / 2)); Start-Sleep -Milliseconds 400 }
  function Koka([string]$rx) { $e = (Get-Date).AddSeconds(60); while ($true) { $t = (ById 'poKoka' (Pln)).Current.Name; if ($t -match $rx) { return $t }; if ((Get-Date) -gt $e) { throw "koka e fletës: '$t', pritej $rx" }; Start-Sleep -Milliseconds 500 } }
  $n = Ndryshime; Keys '{ESC}'; [void](Click '^Prerjet$' 'Button' 5 (Pln)); Settle 120; NoBox; KK 'poPergjate'; $t = Stat; if ($t -notmatch '^\+ prerja 1-1') { throw "vija: $t" }; Settle 120; NoBox; $a = Koka '^K-PO-01 · PRERJA 1-1 · të gjitha katet · pa armim'; Shot 'prerja_objekti'
  KK 'poMeArmim'; Settle 120; NoBox; $b = Koka 'të gjitha katet · me armim'; Settle 120; if ((ById 'poFleta' (Pln)).Current.HelpText -notmatch ' hekura [1-9]') { throw "pa hekur: $((ById 'poFleta' (Pln)).Current.HelpText)" }; Shot 'prerja_armim'
  KK 'poVetem_KATI1'; Settle 120; NoBox; $c = Koka ' · KATI 1 · me armim'; Settle 120; Shot 'prerja_kati'
  KK 'poAksi'; Keys '^a'; Keys '180{ENTER}'; $u = Stat; Settle 120; NoBox; $v = (ById 'poAksi' (Pln)).GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value; if ($v -notmatch '^180') { throw "nga aksi: $v · $u" }
  # vija, armimi, kati dhe largësia: katër hapa mbrapsht dhe prerja nuk është më
  foreach ($i in 1..4) { Keys '^z'; Settle 120; NoBox }; [void](Koka '^$'); if ((Ndryshime) -ne $n) { throw "pas Ctrl+Z: $(Ndryshime), para $n" }
  $x = @(Els '^Plani$' 'Button' (Pln) | Sort-Object T)[-1]; [Inp]::Click($x.X, $x.Y); Settle 90; NoBox; "$t · $a · $b · $c · $u"
}
Step 'plani3: mbyllja pa ndryshime' { MbyllPlanin }
}


# --------------------------------------------------------------- eksporti i gjithë projektit
if (Pjesa 'eksporti') {
Step 'plani i plotë: hapja' { Demo '^Plan i plotë' }
# biblioteka e detajeve: dritarja më vete, pastaj te fleta e një trau; fletët K-D dalin bashkë me projektin te eksportet poshtë
function DetW { Win 'Detajet$' 20 }
function DetFleta { (ById 'fletaDetaje' (DetW)).Current.HelpText }
function Zvarrit($nga, $te, [double]$fx, [double]$fy) { $a = $nga.Current.BoundingRectangle; $b = $te.Current.BoundingRectangle; [Inp]::Drag([int]($a.X + $a.Width / 2), [int]($a.Y + $a.Height / 2), [int]($b.X + $b.Width * $fx), [int]($b.Y + $b.Height * $fy)); Start-Sleep -Milliseconds 600 }
Step 'detajet: fleta gati, një detaj me maus, përmasa e tij dhe Ctrl+Z' {
  [void](Click '^Hap armimin$' 'Button'); [void](Arm); Settle 90; if (-not (KlikId 'skeda_detajet')) { throw 'skeda Detajet është e fikur' }; $w = DetW; Settle; NoBox
  $b = (ById 'detGati_nyjet' $w).Current.BoundingRectangle; [Inp]::Click([int]($b.X + $b.Width / 2), [int]($b.Y + $b.Height / 2)); [void](Until { (DetFleta) -match '^K-D-01 .* detaje 8$' } 60 'fleta gati me 8 detaje'); Settle; $h = DetFleta; Shot 'detajet_fleta_gati'
  Zvarrit (ById 'det_T-06' $w) (ById 'fletaDetaje' $w) 0.5 0.8; [void](Until { (DetFleta) -match ' detaje 9$' } 30 'detaji i tërhequr'); Settle; NoBox
  $b = (ById 'detF_kd' $w).Current.BoundingRectangle; [Inp]::Click([int]($b.X + $b.Width / 2), [int]($b.Y + $b.Height / 2)); Keys '^a'; Keys '12{ENTER}'; $t = (Get-One '^Diametri: 12 cm' 'Text' 20 $w).Name; Settle; Shot 'detajet_permasa'
  $b = (ById 'fletaDetaje' $w).Current.BoundingRectangle; [Inp]::Click([int]($b.Right - 12), [int]($b.Bottom - 12)); Keys '^z'; [void](Get-One '^U kthye ndryshimi' 'Text' 10 $w); Settle; Keys '^z'; [void](Until { (DetFleta) -match ' detaje 8$' } 30 "Ctrl+Z: $(DetFleta)"); NoBox; "$h · $t"
}
Step 'detajet: te fleta e traut' {
  $b = (ById 'skeda_traret' (DetW)).Current.BoundingRectangle; [Inp]::Click([int]($b.X + $b.Width / 2), [int]($b.Y + $b.Height / 2)); [void](Until { (Id 'pamja_Fleta').Current.IsEnabled } 30 'Trarët'); Settle 90; NoBox; if (-not (KlikId 'pamja_Fleta')) { throw 'Fleta është e fikur' }; Settle 90
  if (-not (KlikId 'listaDetajet')) { throw 'lista e detajeve është e fikur' }; Start-Sleep 1; Settle; Zvarrit (Id 'det_T-06') (Id 'fleta') 0.45 0.8; $t = Txt '^\+ .* te K-B-\d+'; Settle; NoBox; Shot 'detajet_te_trau'; CloseWin (Arm); NoBox; $t
}
foreach ($x in 'DWG', 'DXF', 'PDF') {
  Step "eksporti i projektit $x" {
    Front (Win $Kryesorja); [void](Click '^Eksporto projektin' 'Button'); [void](Click "^$x…$" ''); $f = "$Out\projekti.$($x.ToLower())"; SaveAs $f
    $t = Main-Status '^(U ruajtën|GABIM|Asnjë|Skedari është)' 180; if (-not (Test-Path $f)) { throw $t }; "$t $([math]::Round((Get-Item $f).Length / 1MB, 1)) MB"
  }
}
Step 'tabelat e projektit në Excel' {
  Front (Win $Kryesorja); [void](Click '^Eksporto projektin' 'Button'); [void](Click '^Excel: tabelat' ''); $f = "$Out\projekti.xlsx"; SaveAs $f
  $t = Main-Status '^(U ruajtën tabelat|GABIM|Skedari nuk)' 180; if (-not (Test-Path $f)) { throw $t }
  $s = Xl-Sheets $f; foreach ($n in 'PËRMBLEDHJA', 'BETONI', 'HEKURI KOLONAT', 'HEKURI THEMELI', 'PRERJA 12 m', 'KONTROLLI') { if ($s -notcontains $n) { throw "mungon $n te: $($s -join ', ')" } }
  "$($s.Count) fletë, $([int]((Get-Item $f).Length / 1KB)) KB"
}

}

# --------------------------------------------------------------- projekt i vërtetë: hapja, ruajtja, rihapja
if ((Pjesa 'projekti') -and $Json) {
  Step 'projekti nga Revit (vk_cad.json)' {
    Front (Win $Kryesorja); [void](Click '^Revit…$' 'Text'); $d = Win '^Eksporti nga Revit$' 15; Start-Sleep -Milliseconds 700; Paste $Json; Keys '{ENTER}'
    $t = Main-Status '^(Gati:|GABIM|Nuk gjendet)' 120; Settle; if ($t -notmatch '^Gati') { throw $t }; $t
  }
  Step 'projekti: të dhënat e tabelës ruhen pranë projektit' {
    [void](Click '^Të dhënat e projektit…$' 'Button'); $w = Win 'Të dhënat e projektit$'
    $b = (ById 'projekti_investor' $w).Current.BoundingRectangle; [Inp]::Click([int]($b.X + 40), [int]($b.Y + $b.Height / 2)); Keys '^a'; Keys 'Investitori Prova'; Shot 'te_dhenat'
    $b = (ById 'projekti_ruaj' $w).Current.BoundingRectangle; [Inp]::Click([int]($b.X + $b.Width / 2), [int]($b.Y + $b.Height / 2)); $t = Main-Status '^(Të dhënat e projektit u ruajtën|GABIM)' 60; Settle; NoBox
    $m = Join-Path (Split-Path $Json) 'vk_projekti.json'; if (-not (Test-Path $m)) { throw "vk_projekti.json nuk u krijua: $t" }
    if ((Get-Content $m -Raw -Encoding UTF8) -notmatch 'Investitori Prova') { throw 'investitori nuk u ruajt' }; $t
  }
  Step 'projekti: ndryshimi i K1 dhe ruajtja në skedar' {
    [void](Click '^Hap armimin$' 'Button'); [void](Arm); Settle 90; $b = AtRow '^Shufra sipas b' 'Button' '^\+$'; [Inp]::Click($b.X, $b.Y); Settle
    $script:k1 = Txt '^Gjithsej '; [void](Click '^Ruaj ndryshimet$' 'Button' 5 (Arm)); $t = Txt '^(U ruajt|GABIM)'; Settle; NoBox
    $m = Join-Path (Split-Path $Json) 'vk_manual.json'; if (-not (Test-Path $m)) { throw "vk_manual.json nuk u krijua: $t" }; "$($script:k1) · $t"
  }
  Step 'projekti: rregulli i ri ruhet pranë tij' {
    CloseWin (Arm); Front (Win $Kryesorja); [void](Click '^Rregullat konstruktive$' 'Text'); $r = Win 'Rregullat konstruktive$'; Settle 60
    $e = @(Els '' 'Edit' $r | Sort-Object T)[0]; [Inp]::Click($e.X, $e.Y); Keys 'RK-11'; Start-Sleep 1; [void](Click '^Hapi i stafave në mes$' 'Text' 8 $r); Start-Sleep 1; Dump 'rregulli'
    $e = @(Els '' 'Edit' $r | Where-Object { $_.L -gt $r.Current.BoundingRectangle.Right - 400 } | Sort-Object T)[0]; [Inp]::Click($e.X, $e.Y); Keys '^a'; Keys '17,5'; Start-Sleep -Milliseconds 900; Shot 'rregulli_i_ri'
    [void](Click '^Zbato te projekti$' 'Button' 5 $r); $t = (Get-One '(u zbatua|u zbatuan|dështoi)' 'Text' 60 $r).Name; NoBox; CloseWin $r; [void](Box '' 1)
    if (-not (Test-Path (Join-Path (Split-Path $Json) 'vk_rregullat.json'))) { throw "vk_rregullat.json nuk u krijua: $t" }; $t
  }
  Step 'projekti: programi mbyllet, rihapet, ndryshimet janë aty' {
    CloseWin (Win $Kryesorja); [void](Box '' 1); [void]$script:p.WaitForExit(10000); if (-not $script:p.HasExited) { throw 'programi nuk u mbyll' }; $script:p = $null
    Invoke-Item ([Environment]::GetFolderPath('Desktop') + '\VAEKU struct.lnk'); $script:p = Until { Get-Process VaekuStudio -ErrorAction SilentlyContinue | Select-Object -First 1 } 20 'procesi VaekuStudio'
    [void](Win $Kryesorja 40); Settle; Shot 'ballina_me_te_fundit'; [void](Click '^Revit · ' 'Text' 10)
    $t = Main-Status '^(Gati:|GABIM)' 120; Settle; [void](Click '^Hap armimin$' 'Button'); [void](Arm); Settle 90; $k = Txt '^Gjithsej '
    if ($k -ne $script:k1) { throw "para mbylljes '$($script:k1)', pas rihapjes '$k'" }; "$k · $(Txt '^Me dorë') · mesi $(Val (AtRow '^Mesi$' 'Edit')) cm"
  }
  Step 'projekti: mbyllja e dritares' { CloseWin (Arm); NoBox }

  # skedari .vaeku: ruajtja, dyklikimi, programi që mbyllet me forcë, rikuperimi, .bak
  $vaeku = "$env:TEMP\prova skedari\Godina.vaeku"; [void](New-Item -ItemType Directory -Force (Split-Path $vaeku))
  function Skedari([string[]]$rruga) {   # menuja "Skedari ▾" te Ballina, pastaj zërat me radhë
    $w = Win $Kryesorja; Front $w; $b = (ById 'skedari' $w).Current.BoundingRectangle; [Inp]::Click([int]($b.X + $b.Width / 2), [int]($b.Y + $b.Height / 2)); Start-Sleep -Milliseconds 500
    foreach ($z in $rruga) { [void](Click $z 'MenuItem' 8); Start-Sleep -Milliseconds 500 }
  }
  function Titulli([string]$rx, [int]$sec = 15) { Until { $t = (Win $Kryesorja).Current.Name; if ($t -match $rx) { $t } } $sec "titulli '$rx'" }
  function Mbyll-Program { CloseWin (Win $Kryesorja); $q = Box '' 2; if ($q) { throw "pyeti pa pasur ndryshime: $q" }; [void]$script:p.WaitForExit(10000); if (-not $script:p.HasExited) { throw 'programi nuk u mbyll' }; $script:p = $null }
  function Nis-Program([string]$cfare) { Invoke-Item $cfare; $script:p = Until { Get-Process VaekuStudio -ErrorAction SilentlyContinue | Select-Object -First 1 } 20 'procesi VaekuStudio'; [void](Win $Kryesorja 40) }
  function Hap-K1 { [void](Click '^Hap armimin$' 'Button'); [void](Arm); Settle 90; NoBox; Txt '^Gjithsej ' }
  Step 'skedari: Ruaj te një skedar .vaeku' {
    $a = Titulli '^vk_cad\.json – '; Skedari @(); Shot 'skedari_menuja'; Dump 'skedari_menuja'; Keys '{ESC}'
    Skedari '^Ruaj$'; SaveAs $vaeku; $t = Main-Status '^(U ruajt te|GABIM|Ruajtja u anulua)' 60; NoBox; if (-not (Test-Path $vaeku)) { throw $t }
    "$a → $(Titulli '^Godina\.vaeku – ') · $([int]((Get-Item $vaeku).Length / 1KB)) KB"
  }
  Step 'skedari: "Ruaj ndryshimet" te dritarja shkon edhe te skedari' {
    $k = Hap-K1; if ($k -ne $script:k1) { throw "pas ruajtjes si .vaeku: '$k', para saj '$($script:k1)'" }; $h = (Get-FileHash $vaeku).Hash
    $b = AtRow '^Shufra sipas h' 'Button' '^\+$'; [Inp]::Click($b.X, $b.Y); Settle; $script:k2 = Txt '^Gjithsej '; [void](Click '^Ruaj ndryshimet$' 'Button' 5 (Arm)); $t = Txt '^(U ruajt|GABIM)'; Settle; NoBox
    if ((Get-FileHash $vaeku).Hash -eq $h) { throw "skedari nuk ndryshoi · $t" }; if (-not (Test-Path "$vaeku.bak")) { throw 'ruajtja e mëparshme (.bak) mungon' }
    CloseWin (Arm); NoBox; "$k → $($script:k2) · $t · $(Titulli '^Godina\.vaeku – ')"
  }
  Step 'skedari: programi mbyllet, dyklikimi mbi skedar e hap' {
    Mbyll-Program
    # ruajtja automatike çdo 3 sekonda, që hapi tjetër të mos presë 2 minuta
    $c = "$env:APPDATA\VAEKU\vk_cad.json"; $s = if (Test-Path $c) { [IO.File]::ReadAllText($c) } else { '{ "AutosaveMinutes": 2 }' }; if ($s -notmatch '"AutosaveMinutes"') { $s = $s -replace '^\s*\{', '{ "AutosaveMinutes": 2,' }
    [IO.File]::WriteAllText($c, ($s -replace '"AutosaveMinutes":\s*[\d.]+', '"AutosaveMinutes": 0.05'))
    Nis-Program $vaeku; $t = Titulli '^Godina\.vaeku – ' 60; [void](Main-Status '^(Gati:|GABIM)' 60); Settle; $k = Hap-K1; if ($k -ne $script:k2) { throw "para mbylljes '$($script:k2)', pas rihapjes '$k'" }; "$t · $k"
  }
  Step 'skedari: programi mbyllet me forcë, puna rikuperohet' {
    $b = AtRow '^Shufra sipas b' 'Button' '^\+$'; [Inp]::Click($b.X, $b.Y); Settle; $k3 = Txt '^Gjithsej '; if ($k3 -eq $script:k2) { throw 'numri i shufrave nuk ndryshoi' }; $a = Main-Status '^Ruajtur automatikisht' 20; $h = (Get-FileHash $vaeku).Hash
    $script:p.Kill(); [void]$script:p.WaitForExit(10000); $script:p = $null; Start-Sleep 1
    Nis-Program ([Environment]::GetFolderPath('Desktop') + '\VAEKU struct.lnk'); $r = Win '^Rikuperimi i punës$' 20; Start-Sleep 1; Shot 'rikuperimi'; Dump 'rikuperimi'
    $q = (ById 'rikupero' $r).Current.BoundingRectangle; [Inp]::Click([int]($q.X + $q.Width / 2), [int]($q.Y + $q.Height / 2)); [void](Win 'Armimi$' 60); Settle 90; NoBox; $k = Txt '^Gjithsej '; Shot 'pas_rikuperimit'
    if ($k -ne $k3) { throw "para mbylljes me forcë '$k3', pas rikuperimit '$k'" }; if ((Get-FileHash $vaeku).Hash -ne $h) { throw 'skedari ndryshoi pa e ruajtur përdoruesi' }
    Keys '^s'; $t = Txt '^(U ruajt|GABIM)'; Settle; NoBox; if ((Get-FileHash $vaeku).Hash -eq $h) { throw "pas Ctrl+S skedari nuk ndryshoi · $t" }; CloseWin (Arm); NoBox; "$a · $k3 = $k · $t · $(Titulli '^Godina\.vaeku – ')"
  }
  Step 'skedari: modeli i ri nga Revit te i njëjti projekt' {
    Skedari '^Përditëso modelin$', '^Nga Revit \(vk_+cad\.json\)…$'; [void](Win '^Eksporti nga Revit$' 15); Start-Sleep -Milliseconds 700; Paste $Json; Keys '{ENTER}'
    $t = Main-Status '^(Modeli u përditësua|GABIM|Nuk gjendet)' 120; Settle; NoBox; if ($t -notmatch '^Modeli') { throw $t }; $k = Hap-K1; CloseWin (Arm); NoBox; if ($k -eq $script:k1) { throw "hekuri me dorë i skedarit humbi: $k" }
    Start-Sleep 2; $a = Titulli '^Godina\.vaeku'; if ($a -match '\*') { Skedari '^Ruaj$'; [void](Main-Status '^U ruajt te' 60) }; "$k · $t · $a → $(Titulli '^Godina\.vaeku – ')"
  }
  Step 'skedari: ruajtja e mëparshme (.bak) me Ctrl+O, pastaj "T''i ruaj?"' {
    Front (Win $Kryesorja); Keys '^o'; [void](Win '^Hap projektin$' 15); Start-Sleep -Milliseconds 700; Keys '^a'; Paste "$vaeku.bak"; Keys '{ENTER}'
    $t = Main-Status '(ruajtja e mëparshme|^GABIM)' 60; if ($t -match '^GABIM') { throw $t }; Settle; $a = Titulli '^pa emër\* – '; Shot 'skedari_bak'
    [void](Click 'Projekt demo' 'Text'); [void](Click '^Ndërtesë 7 kate' '' 6); $q = Box 'Cancel|Anulo' 6; if ($q -notmatch 'nuk janë ruajtur te skedari') { throw "nuk pyeti për ndryshimet: '$q'" }; Start-Sleep 1; [void](Titulli '^pa emër\* – ' 2)
    [void](Demo '^Ndërtesë 7 kate'); "$a · $q · $(Titulli '^pa emër – ')"
  }
  Step 'skedari: hapja nga "Projektet e fundit"' {
    Front (Win $Kryesorja); Skedari '^Mbyll projektin$'; if (Box '' 1) { throw 'pyeti para mbylljes pa pasur ndryshime' }; [void](Titulli '^VAEKU struct$'); Shot 'pa_projekt'; [void](Click '^Godina\.vaeku · ' 'Text' 10); if (Box '' 1) { throw 'pyeti pa projekt të hapur' }; $t = Titulli '^Godina\.vaeku' 60; Settle; "$t · $(Main-Status '^(Gati:|GABIM)' 30)"
  }
}

# --------------------------------------------------------------- MIDAS i mbyllur
if (Pjesa 'mjetet') {
Step 'MIDAS pa çelës: hapet dritarja Lidhjet' {
  Front (Win $Kryesorja); [void](Click '^Merr nga MIDAS-i i hapur$' 'Text'); $w = Win '^Lidhjet$' 30; Start-Sleep 1; NoBox; $t = (ById 'midas_gjendja' $w).Current.Name; Shot 'lidhjet_pa_celes'
  if ($t -notmatch '^Pa çelës') { throw $t }; Keys '{ESC}'; Start-Sleep 1; "$t · $(Main-Status '^Mungon çelësi' 10)"
}

# --------------------------------------------------------------- biblioteka
Step 'biblioteka: kërkimi, vlera, eksporti' {
  Front (Win $Kryesorja); [void](Click '^Biblioteka e armimit$' 'Text'); $b = Win 'Biblioteka e armimit$'; Settle 60
  $e = @(Els '' 'Edit' $b | Sort-Object T)[0]; [Inp]::Click($e.X, $e.Y); Keys 'romb'; Start-Sleep 1; [void](Click 'romb' 'Text' 8 $b); Settle 60
  $n = AtRow '^NEd$' 'Edit' '' 0 $b; SetBox $n '9000'; Settle 60; $v = (Get-One '^(KALON|NUK KALON):' 'Text' 10 $b).Name; Shot 'biblioteka_NEd_9000'; if ($v -notmatch 'NUK KALON') { throw "NEd = 9000 kN: $v" }
  [void](Click '^Eksporto' 'Button' 5 $b); [void](Click '^DWG…$' '' 5); SaveAs "$Out\biblioteka_romb.dwg"; $t = (Get-One '^(U ruajtën|GABIM|Asnjë)' 'Text' 60 $b).Name; CloseWin $b; NoBox; "$v · $t"
}

# --------------------------------------------------------------- ekran laptopi
Step 'ekrani 1366x768 (laptop)' {
  $r = [Inp]::Screen(1366, 768); Start-Sleep 2; [void](Demo '^Ndërtesë 7 kate'); Shot 'laptop_ballina'
  [void](Click '^Hap armimin$' 'Button'); [void](Arm); Settle 90; Shot 'laptop_armimi'; CloseWin (Arm); NoBox; $r
}
}
# --------------------------------------------------------------- Lidhjet: MIDAS, Revit, Claude, ChatGPT (me një MIDAS dhe një Revit të rremë)
if ((Pjesa 'lidhjet') -and $Json) {
$celesi = 'PROVA' + [guid]::NewGuid().ToString('N'); $ditM = "$Out\midas_kerkesat.txt"; $dok = [Environment]::GetFolderPath('MyDocuments')
$cfg = "$env:APPDATA\Claude\claude_desktop_config.json"; $toml = "$env:USERPROFILE\.codex\config.toml"; $utf8 = New-Object Text.UTF8Encoding $false
$midas = Start-Process powershell -ArgumentList '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSScriptRoot\midas_rreme.ps1`"", '-Porta', '5123', '-Celesi', $celesi, '-Ditari', "`"$ditM`"" -PassThru -WindowStyle Hidden
[void](New-Item -ItemType Directory -Force (Split-Path $cfg), (Split-Path $toml))
[IO.File]::WriteAllText($cfg, (@{ globalShortcut = 'Ctrl+Space'; mcpServers = @{ 'rvt-mcp' = @{ command = 'powershell'; args = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "$PSScriptRoot\revit_rreme.ps1", '-Json', $Json) } } } | ConvertTo-Json -Depth 8), $utf8)
[IO.File]::WriteAllText($toml, "model = `"o`"`n`n[mcp_servers.tjeter]`ncommand = 'x.exe'`n", $utf8)
function Lid { Win '^Lidhjet$' 20 }
function LTxt([string]$id) { (ById $id (Lid)).Current.Name }
# butoni ose fusha me këtë id; kur është poshtë, dritarja rrotullohet deri te ai
function LKlik([string]$id) {
  $w = (Lid).Current.BoundingRectangle
  foreach ($i in 1..12) {
    $b = (ById $id (Lid)).Current.BoundingRectangle; if (-not $b.IsEmpty -and $b.Top -gt $w.Top + 40 -and $b.Bottom -lt $w.Bottom - 12) { break }
    [Inp]::Wheel([int]($w.X + $w.Width / 2), [int]($w.Y + $w.Height / 2), $(if (-not $b.IsEmpty -and $b.Top -le $w.Top + 40) { 1 } else { -1 })); Start-Sleep -Milliseconds 250
  }
  [Inp]::Click([int]($b.X + $b.Width / 2), [int]($b.Y + $b.Height / 2)); Start-Sleep -Milliseconds 300
}
function LRez([string]$id, [int]$sec = 60) { Until { $t = LTxt $id; if ($t -match '^[✓✗] ') { $t } } $sec "rezultati te $id" }
Step 'lidhjet: dritarja nga Ballina' {
  Front (Win $Kryesorja); [void](Click '^Lidhjet: MIDAS, Revit, Claude$' 'Text'); $w = Lid; Start-Sleep 1; Dump 'lidhjet'
  $g = 'midas', 'revit', 'claude', 'gpt', 'autocad' | ForEach-Object { LTxt "${_}_gjendja" }; if (@($g | Where-Object { -not $_ }).Count) { throw 'një kartë pa gjendje' }
  if ($g[0] -notmatch '^Pa çelës') { throw $g[0] }; if ($g[1] -notmatch '^Përdor serverin') { throw $g[1] }; $g[0]
}
Step 'midas: çelësi i gabuar nuk ruhet' {
  LKlik 'midas_adresa'; Keys '^a'; Paste 'http://127.0.0.1:5123/gen'; LKlik 'midas_celesi'; Paste 'GABIM1234567890'; LKlik 'midas_ruaj'; $t = LRez 'midas_rezultati'
  if ($t -notmatch 'nuk u ruajt') { throw $t }; if (Test-Path "$env:APPDATA\VAEKU\midas.key") { throw 'çelësi i gabuar u ruajt' }; $t
}
Step 'midas: çelësi i ri provohet dhe ruhet i shifruar' {
  LKlik 'midas_celesi'; Keys '^a'; Paste "MAPI-Key: $celesi"; LKlik 'midas_ruaj'; $t = Until { $q = LTxt 'midas_rezultati'; if ($q -match '^✓') { $q } } 30 'çelësi i saktë'
  if ($t -notmatch 'KORNIZA E PROVES') { throw $t }; $k = [Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes("$env:APPDATA\VAEKU\midas.key")); if ($k.Contains($celesi)) { throw 'çelësi u ruajt i lexueshëm' }
  if ((Els '' '' (Lid) | ForEach-Object Name) -match $celesi) { throw 'çelësi duket në ekran' }; $t
}
Step 'midas: merr modelin nga API-ja' {
  LKlik 'midas_merr'; $t = Main-Status '^(Gati:|GABIM)' 120; Settle; NoBox; if ($t -notmatch '^Gati') { throw $t }
  "$t · $(@(Get-Content $ditM).Count) kërkesa · $((Get-ChildItem "$dok\VAEKU\MIDAS\raw" -Filter *.json | ForEach-Object BaseName) -join ', ')"
}
Step 'revit: prova e serverit dhe modeli me MCP' {
  Front (Win $Kryesorja); [void](Click '^Lidhjet: MIDAS, Revit, Claude$' 'Text'); [void](Lid); LKlik 'revit_provo'; $a = LRez 'revit_rezultati'; if ($a -notmatch '^✓') { throw $a }; Shot 'revit_provo'
  # projekti i sapomarrë nga MIDAS-i është i hapur pa emër: programi pyet nëse modeli i Revit-it hyn te ai (Po) apo hapet projekt i ri (Jo)
  LKlik 'revit_merr'; $q = Box '^(No|Jo)$' 8; if ($q -notmatch 'Projekti i hapur: pa emër') { throw "nuk pyeti për projektin e hapur: '$q'" }
  Start-Sleep 2; $t = Main-Status '^(Gati:|GABIM|Revit-i )' 180; Settle; NoBox; if ($t -notmatch '^Gati') { throw $t }
  if (-not (Test-Path "$dok\VAEKU\Revit\PROVA REVIT\vk_cad.json")) { throw 'vk_cad.json nuk është te dosja e dokumentit' }; "$a · $t"
}
Step 'chatgpt: lidhja dhe shkëputja te config.toml' {
  Front (Win $Kryesorja); [void](Click '^Lidhjet: MIDAS, Revit, Claude$' 'Text'); [void](Lid); $para = [IO.File]::ReadAllText($toml); LKlik 'gpt_lidh'; $t = LRez 'gpt_rezultati'; $x = [IO.File]::ReadAllText($toml)
  if ($x -notmatch '\[mcp_servers\.vaeku-studio\]' -or -not $x.StartsWith($para.TrimEnd())) { throw "config.toml: $x" }
  Start-Sleep 1; LKlik 'gpt_shkeput'; [void](Until { if ((LTxt 'gpt_rezultati') -match 'u hoq') { 1 } } 20 'shkëputja'); if ([IO.File]::ReadAllText($toml).TrimEnd() -ne $para.TrimEnd()) { throw 'config.toml nuk u kthye siç ishte' }; $t
}
Step 'claude: Lidh shton vetëm VAEKU struct' {
  LKlik 'claude_lidh'; $t = LRez 'claude_rezultati'; if ($t -notmatch '^✓') { throw $t }; $c = [IO.File]::ReadAllText($cfg) | ConvertFrom-Json
  if ($c.globalShortcut -ne 'Ctrl+Space' -or -not $c.mcpServers.'rvt-mcp') { throw 'cilësimet e tjera nuk mbetën' }; $script:ura = $c.mcpServers.'vaeku-studio'; if (-not (Test-Path $script:ura.command)) { throw "ura mungon: $($script:ura.command)" }
  "$t · $($script:ura.command) $($script:ura.args -join ' ')"
}
# ura siç e nis Claude Desktop: komanda dhe argumentet e konfigurimit, JSON-RPC me stdin/stdout
function Ura-Nis {
  $si = New-Object Diagnostics.ProcessStartInfo $script:ura.command, (($script:ura.args | ForEach-Object { "`"$_`"" }) -join ' '); $si.UseShellExecute = $false; $si.RedirectStandardInput = $si.RedirectStandardOutput = $true; $si.CreateNoWindow = $true; $si.StandardOutputEncoding = $utf8
  $script:u = [Diagnostics.Process]::Start($si); $script:uh = New-Object IO.StreamWriter($script:u.StandardInput.BaseStream, $utf8); $script:uh.AutoFlush = $true; $script:ui = 0
  $r = Ura 'initialize' @{ protocolVersion = '2025-06-18'; capabilities = @{}; clientInfo = @{ name = 'claude-ai'; version = '1' } }; $script:uh.WriteLine('{"jsonrpc":"2.0","method":"notifications/initialized"}'); $r
}
function Ura([string]$m, $p, [int]$sec = 120) {
  $script:ui++; $script:uh.WriteLine((@{ jsonrpc = '2.0'; id = $script:ui; method = $m; params = $p } | ConvertTo-Json -Depth 20 -Compress)); $rt = $script:u.StandardOutput.ReadLineAsync()
  if (-not $rt.Wait($sec * 1000)) { throw "ura nuk u përgjigj për $sec s ($m)" }; $r = $rt.Result | ConvertFrom-Json; if ($r.error) { throw "$m : $($r.error.message)" }; $r.result
}
# një mjet: teksti i tij; $png = ku ruhet pamja
function Mjeti([string]$n, $a = @{}, [string]$png = '') {
  $r = Ura 'tools/call' @{ name = $n; arguments = $a }; $t = @($r.content | Where-Object type -eq 'text' | ForEach-Object text) -join ' '; if ($r.isError) { throw "$n : $t" }
  if ($png) { $i = @($r.content | Where-Object type -eq 'image')[0]; if (-not $i) { throw "$n pa pamje" }; [IO.File]::WriteAllBytes("$Out\$png.png", [Convert]::FromBase64String($i.data)) }; $t
}
Step 'claude: ura e vërtetë, drita jeshile' {
  $r = Ura-Nis; $m = @((Ura 'tools/list' @{}).tools).Count; $t = Until { $q = LTxt 'claude_gjendja'; if ($q -match '^I lidhur tani') { $q } } 20 'drita jeshile'; Shot 'drita'; Keys '{ESC}'
  "$($r.serverInfo.name), $m mjete · $t"
}
Step 'claude: gjendja, elementet, fleta si pamje' {
  $a = Mjeti 'status'; if ($a -notmatch 'PROVA REVIT') { throw $a }; $l = Mjeti 'list_elements' @{ kind = 'columns' }; if ($l -notmatch '\| (kolonë:\S+) \|') { throw $l }; $script:ref = $Matches[1]
  $f = Mjeti 'sheet_image' @{ kind = 'columns'; mark = 'K1' } 'claude_K1'; "$(($a -split "`n")[0]) · $($script:ref) · $f"
}
Step 'claude: hekuri i K1 shihet direkt te dritarja' {
  [void](Mjeti 'open_window' @{ kind = 'columns'; mark = 'K1' }); $n0 = Txt '^Gjithsej '; $t = Mjeti 'set_column_rebar' @{ target = 'K1'; longitudinal = '12Ø20'; stirrups = '8/10/15' }; Settle 60; NoBox; $n1 = Txt '^Gjithsej '
  if ($n1 -notmatch '12Ø20') { throw "te dritarja: $n0 → $n1 · $t" }; if (-not (Test-Path "$dok\VAEKU\Revit\PROVA REVIT\vk_manual.json")) { throw 'vk_manual.json nuk u ruajt' }
  [void](Mjeti 'window_image' @{} 'claude_dritarja'); "$n0 → $n1 · $(($t -split "`n")[0])"
}
Step 'claude: ndryshimet e paruajtura nuk preken' {
  $b = AtRow '^Shufra sipas b' 'Button' '^\+$'; [Inp]::Click($b.X, $b.Y); Settle; $gab = ''; try { $gab = Mjeti 'set_rules' @{ rules = @{ class = 'DCH' } } } catch { $gab = "$_" }; if ($gab -notmatch 'paruajtura') { throw $gab }
  CloseWin (Arm); $q = Box '^(No|Jo)$' 5; "$gab · $q"
}
Step 'claude: plani, rregullat, sasitë, DWG' {
  $l = Mjeti 'list_elements' @{ kind = 'plan' }; if ($l -notmatch '(?m)^  (\S+) \| K1') { throw $l }; $id = $Matches[1]; $p = Mjeti 'edit_plan' @{ steps = @(@{ do = 'move'; ids = @($id); dx = 15 }) }; if ($p -notmatch 'Vetëm provë') { throw $p }
  $r = Mjeti 'set_rules' @{ rules = @{ class = 'DCH' } }; $q = Mjeti 'quantities'; if ($q -notmatch 'GJITHSEJ') { throw $q }; $d = Mjeti 'export' @{ format = 'dwg'; kind = 'columns'; marks = 'K1'; path = "$Out\claude_K1.dwg" }; if (-not (Test-Path "$Out\claude_K1.dwg")) { throw $d }
  "$(($p -split "`n")[0]) · $(($r -split "`n")[0]) · $d"
}
Step 'claude: mbyllja e urës, drita fiket' {
  $script:uh.Close(); [void]$script:u.WaitForExit(5000); if (-not $script:u.HasExited) { throw 'ura nuk u mbyll' }
  Front (Win $Kryesorja); [void](Click '^Lidhjet: MIDAS, Revit, Claude$' 'Text'); $t = Until { $q = LTxt 'claude_gjendja'; if ($q -notmatch '^I lidhur tani') { $q } } 15 'drita e fikur'; Keys '{ESC}'; $t
}
Step 'claude: start e hap programin e mbyllur' {
  CloseWin (Win $Kryesorja); [void]$script:p.WaitForExit(10000); if (-not $script:p.HasExited) { throw 'programi nuk u mbyll' }; $script:p = $null
  [void](Ura-Nis); $a = ''; try { $a = Mjeti 'status' } catch { $a = "$_" }; if ($a -notmatch 'nuk është i hapur') { throw $a }
  $t = Mjeti 'start'; $script:p = Get-Process VaekuStudio | Select-Object -First 1; [void](Win $Kryesorja 40); $script:uh.Close(); [void]$script:u.WaitForExit(5000); if ($script:p.HasExited) { throw 'programi u mbyll bashkë me urën' }; $t
}
Step 'midas: çelësi mbetet pas rihapjes' {
  [void](Click '^Lidhjet: MIDAS, Revit, Claude$' 'Text'); LKlik 'midas_provo'; $t = LRez 'midas_rezultati'; if ($t -notmatch '^✓') { throw $t }; LKlik 'midas_hiq'; Start-Sleep 1; if (Test-Path "$env:APPDATA\VAEKU\midas.key") { throw 'çelësi nuk u fshi' }; Keys '{ESC}'; $t
}
try { $midas.Kill() } catch { }
}
Step 'mbyllja e programit' {
  # një demo me ndryshime të ruajtura te dritaret, por ende pa skedar: programi pyet; "Anulo" e lë hapur, "Jo" e mbyll. Pa ndryshime nuk pyet.
  $pyet = $script:only -in 'kolonat', 'muret', 'dritaret', 'dritaret2', 'plani', 'eksporti'
  CloseWin (Win $Kryesorja); $q = Box '' $(if ($pyet) { 6 } else { 1 })
  if ($pyet) {
    if ($q -notmatch 'nuk janë ruajtur te skedari') { throw "nuk pyeti për ndryshimet pa skedar: '$q'" }; Shot 'mbyllja_pyetja'
    [void](Box 'Cancel|Anulo' 2); Start-Sleep 1; CloseWin (Win $Kryesorja 5); [void](Box '^(No|Jo)$' 6)
  }
  elseif ($q -and $script:only) { [void](Box '^(No|Jo)$' 2); throw "pyeti pa pasur ndryshime: $q" }
  elseif ($q) { [void](Box '^(No|Jo)$' 2) }
  [void]$script:p.WaitForExit(10000)
  if (-not $script:p.HasExited) {
    # gjendja për diagnozë; pastaj ✕ me maus, si përdoruesi. Kërkesa e UIA-s ndonjëherë nuk arrin te programi (atëherë ditari nuk ka asnjë rresht MBYLLJA): vlen klikimi.
    $w = Win $Kryesorja; $s = try { "$($w.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Current.WindowInteractionState)" } catch { "$_" }; $l = "$env:LOCALAPPDATA\VAEKU\VaekuStudio.log"
    $a = [bool](@(Get-Content $l -Encoding UTF8 -ErrorAction SilentlyContinue | Select-Object -Last 4) -match 'MBYLLJA'); $script:p.Refresh()
    $d = "kërkesa arriti: $a · dritarja: e ndezur $($w.Current.IsEnabled), $s · përgjigjet: $($script:p.Responding) · dritaret: $((Tops | ForEach-Object { $_.Current.Name }) -join ' | ')"; Shot 'mbyllja_1'
    Front $w; $b = $w.Current.BoundingRectangle; [Inp]::Click([int]($b.Right - 24), [int]($b.Y + 16)); if (Box '' 3) { [void](Box '^(No|Jo)$' 2) }; [void]$script:p.WaitForExit(20000)
    if ($a -or -not $script:p.HasExited) { throw "programi nuk u mbyll me kërkesën e parë ($d) · me ✕: $(if ($script:p.HasExited) { 'po' } else { 'jo' })" }; Say "    KUJDES: mbyllja u bë me ✕, kërkesa e parë nuk arriti te programi ($d)"
  }
  "kodi $($script:p.ExitCode)$(if ($q) { " · $q" })"
}
