# Prova e VAEKU struct si përdorues: UI Automation për të gjetur butonat, maus dhe tastierë e vërtetë për t'i shtypur.
# Punon në Windows PowerShell 5.1 (ai që ka çdo Windows). Raporti: $Out\raporti.txt, një pamje e ekranit për çdo hap.
param(
  [Parameter(Mandatory = $true)][string]$Out,      # dosja e raportit
  [string]$Json = '',                              # vk_cad.json i një projekti (prova e ruajtjes dhe e rihapjes)
  [string]$Pjesa = ''                              # vetëm kjo pjesë: kolonat, muret, dritaret, dritaret2, dritaret3, fillimi, plani, plani2, plani3, eksporti, projekti, mjetet, lidhjet
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms, System.Drawing, WindowsBase
Add-Type @"
using System; using System.Runtime.InteropServices; using System.Threading;
public static class Inp {
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] static extern void mouse_event(uint f, int x, int y, int d, UIntPtr e);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)] public struct DEVMODE {
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName; public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra; public int dmFields;
    public int dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput; public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName; public short dmLogPixels; public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
    public int a, b, c, d, e, f, g, h; }
  [DllImport("user32.dll", CharSet = CharSet.Ansi)] static extern int EnumDisplaySettings(string n, int m, ref DEVMODE d);
  [DllImport("user32.dll", CharSet = CharSet.Ansi)] static extern int ChangeDisplaySettings(ref DEVMODE d, int f);
  public static string Screen(int w, int h) { var d = new DEVMODE(); d.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE)); EnumDisplaySettings(null, -1, ref d);
    d.dmPelsWidth = w; d.dmPelsHeight = h; d.dmFields = 0x80000 | 0x100000; return "ChangeDisplaySettings " + ChangeDisplaySettings(ref d, 0); }
  // dialogët e Windows-it (MessageBox): teksti dhe butonat lexohen me Win32
  delegate bool EnumProc(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr p, EnumProc f, IntPtr l);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder s, int n);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, System.Text.StringBuilder s, int n);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [StructLayout(LayoutKind.Sequential)] struct RC { public int L, T, R, B; }
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RC r);
  static string Cls(IntPtr h) { var s = new System.Text.StringBuilder(256); GetClassName(h, s, 256); return s.ToString(); }
  static string Text(IntPtr h) { var s = new System.Text.StringBuilder(2048); GetWindowText(h, s, 2048); return s.ToString(); }
  // rreshtat "Klasa|teksti|x|y" të dialogut të hapur; i pari është titulli; bosh = asnjë dialog
  public static string[] Dialog(int pid) {
    IntPtr dlg = IntPtr.Zero;
    EnumWindows((h, l) => { uint p; GetWindowThreadProcessId(h, out p); if (p == pid && IsWindowVisible(h) && Cls(h) == "#32770") { dlg = h; return false; } return true; }, IntPtr.Zero);
    var r = new System.Collections.Generic.List<string>(); if (dlg == IntPtr.Zero) return r.ToArray();
    r.Add("titulli|" + Text(dlg) + "|0|0");
    EnumChildWindows(dlg, (h, l) => { if (IsWindowVisible(h)) { RC c; GetWindowRect(h, out c); string t = Text(h).Replace("&", "").Replace("\r", " ").Replace("\n", " ").Replace("|", "/"); if (t.Length > 0) r.Add(Cls(h) + "|" + t + "|" + (c.L + c.R) / 2 + "|" + (c.T + c.B) / 2); } return true; }, IntPtr.Zero);
    return r.ToArray(); }
  public static void Move(int x, int y) { SetCursorPos(x, y); Thread.Sleep(60); mouse_event(1, 1, 0, 0, UIntPtr.Zero); mouse_event(1, -1, 0, 0, UIntPtr.Zero); Thread.Sleep(60); }
  public static void Click(int x, int y) { Move(x, y); mouse_event(2, 0, 0, 0, UIntPtr.Zero); Thread.Sleep(50); mouse_event(4, 0, 0, 0, UIntPtr.Zero); Thread.Sleep(80); }
  [DllImport("user32.dll")] static extern void keybd_event(byte k, byte s, uint f, UIntPtr e);
  public static void CtrlClick(int x, int y) { Move(x, y); keybd_event(17, 0, 0, UIntPtr.Zero); Thread.Sleep(60); try { Click(x, y); } finally { keybd_event(17, 0, 2, UIntPtr.Zero); Thread.Sleep(60); } }
  public static void Right(int x, int y) { Move(x, y); mouse_event(8, 0, 0, 0, UIntPtr.Zero); Thread.Sleep(50); mouse_event(16, 0, 0, 0, UIntPtr.Zero); Thread.Sleep(80); }
  public static void Drag(int x, int y, int x2, int y2) { Move(x, y); mouse_event(2, 0, 0, 0, UIntPtr.Zero); Thread.Sleep(100);
    for (int i = 1; i <= 12; i++) { SetCursorPos(x + (x2 - x) * i / 12, y + (y2 - y) * i / 12); Thread.Sleep(30); } mouse_event(4, 0, 0, 0, UIntPtr.Zero); Thread.Sleep(120); }
  public static void Wheel(int x, int y, int n) { Move(x, y); for (int i = 0; i < Math.Abs(n); i++) { mouse_event(0x800, 0, 0, n > 0 ? 120 : -120, UIntPtr.Zero); Thread.Sleep(40); } }
}
"@
[void][Inp]::SetProcessDPIAware()
$AE = [System.Windows.Automation.AutomationElement]; $TS = [System.Windows.Automation.TreeScope]; $CT = [System.Windows.Automation.ControlType]
New-Item -ItemType Directory -Force $Out | Out-Null
$script:rep = New-Object System.Collections.Generic.List[string]; $script:bad = 0; $script:n = 0; $script:p = $null; $script:only = $Pjesa
$Kryesorja = '(^| – )VAEKU struct$'      # "VAEKU struct" ose "Godina.vaeku* – VAEKU struct"

function Pjesa([string]$x) { -not $script:only -or $script:only -eq $x }
function Say([string]$s) { $script:rep.Add($s); Write-Host $s; [IO.File]::WriteAllLines("$Out\raporti.txt", $script:rep, (New-Object Text.UTF8Encoding $true)) }

function Shot([string]$name) {
  $b = [System.Windows.Forms.SystemInformation]::VirtualScreen
  $bmp = New-Object Drawing.Bitmap $b.Width, $b.Height; $g = [Drawing.Graphics]::FromImage($bmp)
  try { $g.CopyFromScreen($b.Location, [Drawing.Point]::Empty, $b.Size); $bmp.Save("$Out\$name.png") } catch { Say "    (pamja $name nuk u mor: $($_.Exception.Message))" } finally { $g.Dispose(); $bmp.Dispose() }
}

function Tops {
  if (-not $script:p) { return @() }
  $c = New-Object System.Windows.Automation.PropertyCondition($AE::ProcessIdProperty, $script:p.Id)
  @($AE::RootElement.FindAll($TS::Children, $c))
}

# elementet me emrin sipas regex-it: Name, Type, X, Y (qendra), L, T, W, H, On, El
function Els([string]$rx, [string]$type = '', $root = $null) {
  $roots = if ($root) { @($root) } else { Tops }
  $cr = New-Object System.Windows.Automation.CacheRequest
  foreach ($q in $AE::NameProperty, $AE::ControlTypeProperty, $AE::BoundingRectangleProperty, $AE::IsEnabledProperty, $AE::IsOffscreenProperty, $AE::AutomationIdProperty) { $cr.Add($q) }
  $act = $cr.Activate()
  try {
    foreach ($r in $roots) {
      try { $all = $r.FindAll($TS::Subtree, [System.Windows.Automation.Condition]::TrueCondition) } catch { continue }
      foreach ($e in $all) {
        $c = $e.Cached; $nm = [string]$c.Name; $ty = $c.ControlType.ProgrammaticName -replace 'ControlType.', ''
        if ($type -and $ty -ne $type) { continue }
        if ($nm -notmatch $rx) { continue }
        $b = $c.BoundingRectangle; if ($b.IsEmpty -or $b.Width -le 0) { continue }
        [pscustomobject]@{ Name = $nm; Type = $ty; X = [int]($b.X + $b.Width / 2); Y = [int]($b.Y + $b.Height / 2); L = [int]$b.X; T = [int]$b.Y; W = [int]$b.Width; H = [int]$b.Height; On = $c.IsEnabled; Off = $c.IsOffscreen; Id = [string]$c.AutomationId; El = $e }
      }
    }
  } finally { $act.Dispose() }
}

function Until([scriptblock]$c, [int]$sec, [string]$what) {
  $end = (Get-Date).AddSeconds($sec)
  while ($true) {
    $r = & $c; if ($r) { return $r }
    if ($script:p -and $script:p.HasExited) { throw "programi u mbyll vetë (kodi $($script:p.ExitCode)) kur pritej: $what" }
    if ((Get-Date) -gt $end) { throw "pas $sec s nuk doli: $what" }
    Start-Sleep -Milliseconds 200
  }
}

function Get-One([string]$rx, [string]$type = '', [int]$sec = 15, $root = $null) { @(Until { @(Els $rx $type $root | Where-Object { -not $_.Off }) } $sec "$type '$rx'")[0] }
function Click([string]$rx, [string]$type = '', [int]$sec = 15, $root = $null) { $e = Get-One $rx $type $sec $root; if (-not $e.On) { throw "'$($e.Name)' është i fikur" }; [Inp]::Click($e.X, $e.Y); $e }
function Keys([string]$k) { [System.Windows.Forms.SendKeys]::SendWait($k); Start-Sleep -Milliseconds 150 }
function Paste([string]$t) { [System.Windows.Forms.Clipboard]::SetText($t); Keys '^v' }

# dritarja ka mbaruar: asnjë "duke …" dhe tekstet nuk ndryshojnë për 1.2 s
function Settle([int]$sec = 60) {
  $end = (Get-Date).AddSeconds($sec); $last = ''; $since = Get-Date; $was = @(); $diff = ''; $hist = @(); $n = 0
  while ($true) {
    $q0 = Get-Date; $t = @(Els '.' 'Text'); $rd = ((Get-Date) - $q0).TotalSeconds; if ($rd -gt 12) { Say "    KUJDES: dritarja nuk u përgjigj për $([math]::Round($rd)) s" }; $h = ($t | ForEach-Object Name) -join '|'
    $busy = @($t | Where-Object { $_.Name -match '^(duke |3D…$)' -and -not $_.Off }).Count -gt 0
    $n++; if ($h -ne $last -and $last) {
      # çfarë u shtua (+), çfarë iku (−), edhe kur i njëjti tekst del më shumë herë; përndryshe vetëm renditja
      $nm = @($t | ForEach-Object Name); $ch = @(Compare-Object @($was) @($nm) | Select-Object -First 6 | ForEach-Object { "$(if ($_.SideIndicator -eq '=>') { '+' } else { '−' })$($_.InputObject)" })
      $diff = "$($was.Count)→$($nm.Count) " + $(if ($ch.Count) { $ch -join ' | ' } else { 'renditja' }); $hist = @(@($hist) + $diff | Select-Object -Last 3)
    }; $was = @($t | ForEach-Object Name)
    if ($h -ne $last -or $busy) { $last = $h; $since = Get-Date } elseif (((Get-Date) - $since).TotalMilliseconds -gt 1200) { return }
    if ((Get-Date) -gt $end -and $n -ge 6) { throw "dritarja nuk u qetësua për $sec s ($n lexime, në punë: $busy, ndryshoi: '$($hist -join ' // ')'): $(($t | Where-Object { $_.Name -match '…' } | ForEach-Object Name) -join ' / ')" }
    Start-Sleep -Milliseconds 250
  }
}

function Win([string]$rx, [int]$sec = 20) { Until { foreach ($w in (Tops)) { if ($w.Current.Name -match $rx) { return $w }; foreach ($c in @($w.FindAll($TS::Children, (New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, $CT::Window))))) { if ($c.Current.Name -match $rx) { return $c } } } } $sec "dritarja '$rx'" }
function Front($w) { [void][Inp]::SetForegroundWindow([IntPtr]$w.Current.NativeWindowHandle); Start-Sleep -Milliseconds 300 }
function CloseWin($w) { $w.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close(); Start-Sleep -Milliseconds 500 }
# ndërsa dritarja është e zënë, UIA kthen ndonjëherë pemën e paplotë: provohet deri në 10 s
function ById([string]$id, $root = $null) {
  $c = New-Object System.Windows.Automation.PropertyCondition($AE::AutomationIdProperty, $id); $end = (Get-Date).AddSeconds(10)
  while ($true) { $r = if ($root) { $root } else { Pln }; $e = $r.FindFirst($TS::Descendants, $c); if ($e) { return $e }; if ((Get-Date) -gt $end) { throw "nuk gjendet '$id'" }; Start-Sleep -Milliseconds 400 }
}

function Step([string]$name, [scriptblock]$do) {
  $script:n++; $sw = [Diagnostics.Stopwatch]::StartNew()
  try { $r = & $do; $ok = $true } catch { $r = "$($_.Exception.Message)  [rreshti $($_.InvocationInfo.ScriptLineNumber)]"; $ok = $false; $script:bad++ }
  $txt = (@($r) | Where-Object { $_ -is [string] }) -join ' · '
  Say ("{0} {1:00} {2} ({3:0.0} s){4}" -f $(if ($ok) { 'OK   ' } else { 'GABIM' }), $script:n, $name, $sw.Elapsed.TotalSeconds, $(if ($txt) { ": $txt" } else { '' }))
  Shot ("{0:00}_{1}" -f $script:n, ($name -replace '[^\w]+', '_'))
}

function Dump([string]$name) {
  $l = foreach ($w in (Tops)) { "== $($w.Current.Name)"; foreach ($e in (Els '' '' $w)) { "{0,-12} [{1},{2} {3}x{4}] {5}{6}  «{7}» {8}" -f $e.Type, $e.L, $e.T, $e.W, $e.H, $(if ($e.On) { '' } else { 'fikur ' }), $(if ($e.Off) { 'jashtë ' } else { '' }), $e.Name, $e.Id } }
  [IO.File]::WriteAllLines("$Out\pema_$name.txt", @($l), (New-Object Text.UTF8Encoding $true))
}

function SaveAs([string]$path) {
  $d = Win '^(Eksporto fletët|Eksporto tabelën|Eksporto tabelat|Eksporto modelin|Lista e ndryshimeve|Ruaj|Eksporti)' 20; Start-Sleep -Milliseconds 700
  Keys '^a'; Paste $path; Keys '{ENTER}'
}
# fletët e një skedari Excel, të lexuara direkt nga skedari (Excel-i nuk është i instaluar te makina e provës)
function Xl-Sheets([string]$path) {
  Add-Type -AssemblyName System.IO.Compression.FileSystem
  $z = [IO.Compression.ZipFile]::OpenRead($path)
  try { $r = New-Object IO.StreamReader($z.GetEntry('xl/workbook.xml').Open(), [Text.Encoding]::UTF8); $x = [xml]$r.ReadToEnd(); $r.Close() } finally { $z.Dispose() }
  @($x.workbook.sheets.sheet | ForEach-Object { $_.name })
}
function Main-Status([string]$rx, [int]$sec) { (Get-One $rx 'Text' $sec (Win $Kryesorja)).Name }

. "$PSScriptRoot\hapat.ps1"

if ($script:p -and -not $script:p.HasExited) { try { $script:p.Kill() } catch { } }
$log = "$env:LOCALAPPDATA\VAEKU\VaekuStudio.log"
if (Test-Path $log) { Copy-Item $log "$Out\ditari.txt"; $e = @(Get-Content $log -Encoding UTF8 | Where-Object { $_ -match 'GABIM|UNHANDLED|Exception' }); Say "ditari i programit: $($e.Count) gabime"; $e | Select-Object -First 10 | ForEach-Object { Say "    $_" }; if ($e.Count) { $script:bad++ } }
Say $(if ($script:bad) { "DËSHTUAN $($script:bad)" } else { 'NË RREGULL' })
exit $(if ($script:bad) { 1 } else { 0 })
