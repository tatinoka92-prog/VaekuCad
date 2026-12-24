# MIDAS-i i rremë për provën: API-ja lokale e një kornize të vogël (3 x 2 kolona, 2 kate). Çelësi i saktë te -Celesi; çdo tjetër merr 401.
param([int]$Porta = 5123, [string]$Celesi, [string]$Ditari)
$ErrorActionPreference = 'Stop'
$inv = [Globalization.CultureInfo]::InvariantCulture
function N([double]$v) { $v.ToString($inv) }
$nyje = @(); $el = @(); $kol = @(); $n = 0; $e = 0
foreach ($k in 0..2) { foreach ($y in 0, 5) { foreach ($x in 0, 6, 12) { $n++; $nyje += "`"$n`":{`"X`":$x,`"Y`":$y,`"Z`":$(N (3.2 * $k))}" } } }
foreach ($k in 0..1) { foreach ($i in 1..6) { $e++; $kol += $e; $el += "`"$e`":{`"TYPE`":`"BEAM`",`"MATL`":1,`"SECT`":1,`"NODE`":[$($i + 6 * $k),$($i + 6 * ($k + 1)),0,0,0,0,0,0],`"ANGLE`":0}" } }
foreach ($k in 1..2) { foreach ($q in @(1, 2), @(2, 3), @(4, 5), @(5, 6), @(1, 4), @(2, 5), @(3, 6)) { $e++; $el += "`"$e`":{`"TYPE`":`"BEAM`",`"MATL`":1,`"SECT`":2,`"NODE`":[$($q[0] + 6 * $k),$($q[1] + 6 * $k),0,0,0,0,0,0],`"ANGLE`":0}" } }
$t = @{
  UNIT = '{"UNIT":{"1":{"FORCE":"KN","DIST":"M"}}}'
  NODE = "{`"NODE`":{$($nyje -join ',')}}"
  ELEM = "{`"ELEM`":{$($el -join ',')}}"
  SECT = '{"SECT":{"1":{"SECTTYPE":"DBUSER","SECT_NAME":"K 40x50","SECT_BEFORE":{"SHAPE":"SB","SECT_I":{"vSIZE":[0.5,0.4]}}},"2":{"SECTTYPE":"DBUSER","SECT_NAME":"T 30x50","SECT_BEFORE":{"SHAPE":"SB","SECT_I":{"vSIZE":[0.5,0.3]}}}}}'
  STOR = '{"STOR":{"1":{"STORY_NAME":"PERDHE","STORY_LEVEL":0},"2":{"STORY_NAME":"KATI 1","STORY_LEVEL":3.2},"3":{"STORY_NAME":"TARACA","STORY_LEVEL":6.4}}}'
  PJCF = '{"PJCF":{"1":{"PROJECT":"KORNIZA E PROVES"}}}'
  STLD = '{"STLD":{"1":{"NAME":"DL","TYPE":"D"}}}'
  'LCOM-CONC' = '{"LCOM-CONC":{"1":{"NAME":"cLCB1","ACTIVE":"STRENGTH","vCOMB":[{"ANAL":"ST","LCNAME":"DL","FACTOR":1.35}]}}}'
}
$forcat = ($kol | ForEach-Object { "[$_,$_,`"cLCB1(CBC)`",`"I[1]`",-900,4,10,0,60,20],[$_,$_,`"cLCB1(CBC)`",`"J[2]`",-880,4,10,0,-50,-15]" }) -join ','
$t['TABELA'] = '{"VK":{"FORCE":"kN","DIST":"m","HEAD":["Index","Elem","Load","Part","Axial","Shear-y","Shear-z","Torsion","Moment-y","Moment-z"],"DATA":[' + $forcat + ']}}'
$h = New-Object Net.HttpListener; $h.Prefixes.Add("http://127.0.0.1:$Porta/"); $h.Start()
while ($h.IsListening) {
  $c = $h.GetContext(); $rr = $c.Request.Url.AbsolutePath.Trim('/'); $ok = $c.Request.Headers['MAPI-Key'] -ceq $Celesi
  Add-Content $Ditari "$($c.Request.HttpMethod) $rr $(if ($ok) { 'ok' } else { '401' })"
  $emri = if ($rr -match '^gen/db/(.+)$') { $Matches[1] } elseif ($rr -eq 'gen/post/table') { 'TABELA' } else { '' }
  if (-not $ok) { $c.Response.StatusCode = 401; $b = '{"message":"invalid key"}' } elseif ($t.ContainsKey($emri)) { $b = $t[$emri] } else { $c.Response.StatusCode = 404; $b = '{"message":"no data"}' }
  $q = [Text.Encoding]::UTF8.GetBytes($b); $c.Response.ContentType = 'application/json'; $c.Response.OutputStream.Write($q, 0, $q.Length); $c.Response.Close()
}
