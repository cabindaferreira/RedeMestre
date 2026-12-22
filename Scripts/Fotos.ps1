# Fotos do programa com dados de exemplo, para o README (usado pelo workflow redemestre-windows.yml, depois do ensaio).
param([string]$Exe, [string]$Saida)
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms, System.Drawing
Add-Type @"
using System; using System.Runtime.InteropServices;
public struct RECT { public int L, T, R, B; }
public static class Win {
  [DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr h, int x, int y, int w, int a, bool r);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT r, int s);
}
"@
$ae = [System.Windows.Automation.AutomationElement]; $ct = [System.Windows.Automation.ControlType]
$dados = "$([Environment]::GetFolderPath('MyDocuments'))\RedeMestre\Settings"
$semBom = New-Object System.Text.UTF8Encoding($false)
Set-DisplayResolution -Width 1600 -Height 900 -Force

$agora = (Get-Date).ToString("yyyy-MM-ddTHH:mm:ss"); $n = 0
$lista = @(
    @("Router principal", "RT-SEDE", "192.168.10.1", "MikroTik", "Router", "Sala de TI", "Online", $true),
    @("Switch piso 0", "SW-P0", "192.168.10.2", "Cisco Systems", "Switch", "Bastidor A", "Online", $true),
    @("Switch piso 1", "SW-P1", "192.168.10.3", "Cisco Systems", "Switch", "Bastidor B", "Online", $true),
    @("Wi-Fi da entrada", "AP-01", "192.168.10.10", "Ubiquiti Inc", "AccessPoint", "Entrada", "Online", $true),
    @("Wi-Fi da sala", "AP-02", "192.168.10.11", "Ubiquiti Inc", "AccessPoint", "Sala 2", "Offline", $true),
    @("Servidor de ficheiros", "SRV-DADOS", "192.168.10.20", "Dell Inc.", "Server", "Sala de TI", "Online", $true),
    @("Impressora", "HP-M428", "192.168.10.40", "HP Inc.", "Printer", "Secretaria", "Online", $true),
    @("Camera do portao", "CAM-01", "192.168.10.40", "Hikvision", "Camera", "Portao", "Online", $true),
    @("Computador da loja", "PC-LOJA", "192.168.10.51", "Lenovo", "Computer", "Loja", "Online", $true),
    @("", "android-7f3a", "192.168.10.87", "Samsung Electronics", "Phone", "", "Online", $false))
$inv = @{ FormatVersion = 1
    Devices = @($lista | ForEach-Object { $n++; @{ Name = $_[0]; Hostname = $_[1]; IPAddress = $_[2]; MACAddress = "00:11:22:33:44:$($n.ToString('X2'))"; Vendor = $_[3]; Type = $_[4]; Location = $_[5]; Status = $_[6]; IsAuthorized = $_[7]; FirstSeen = $agora; LastSeen = $agora } })
    PatchPorts = @(1..12 | ForEach-Object { @{ Panel = "Painel A"; Port = "$_"; Outlet = "Sala $([math]::Ceiling($_ / 3)) - tomada $_"; Switch = "SW-P0"; SwitchPort = "Gi0/$_"; VLAN = $(if ($_ -le 8) { "10" } else { "20" }) } }) }
[IO.File]::WriteAllText("$dados\Inventory.json", ($inv | ConvertTo-Json -Depth 5), $semBom)
$s = Get-Content "$dados\Settings.json" -Raw -Encoding UTF8 | ConvertFrom-Json
$s.Inventory_ScanRange = "192.168.10.0/24"
[IO.File]::WriteAllText("$dados\Settings.json", ($s | ConvertTo-Json -Depth 20), $semBom)

$p = Start-Process $Exe "--application:Inventory" -PassThru
for ($i = 0; $i -lt 60 -and $p.MainWindowHandle -eq 0; $i++) { Start-Sleep 1; $p.Refresh() }
Start-Sleep 6; $p.Refresh(); $h = $p.MainWindowHandle
[Win]::ShowWindow($h, 9) | Out-Null; [Win]::MoveWindow($h, 60, 20, 1400, 800, $true) | Out-Null
[Win]::SetForegroundWindow($h) | Out-Null; Start-Sleep 2

function Achar($nome, $tipo) {
    $c = New-Object System.Windows.Automation.AndCondition((New-Object System.Windows.Automation.PropertyCondition($ae::NameProperty, $nome)), (New-Object System.Windows.Automation.PropertyCondition($ae::ControlTypeProperty, $tipo)))
    for ($i = 0; $i -lt 30; $i++) { $e = $ae::FromHandle($h).FindFirst("Descendants", $c); if ($e) { return $e }; Start-Sleep 1 }
    throw "Nao encontrei '$nome'"
}
function Abrir($nome, $tipo) { (Achar $nome $tipo).GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep 2 }
function Pagina($nome) { (Achar $nome $ct::Button).GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep 2 }
function Carregar($nome) {
    $e = $ae::FromHandle($h).FindFirst("Descendants", (New-Object System.Windows.Automation.PropertyCondition($ae::NameProperty, $nome)))
    while ($e.Current.ControlType -ne $ct::Button) { $e = [System.Windows.Automation.TreeWalker]::RawViewWalker.GetParent($e) }
    $e.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
}
function Campo($id, $texto) {
    $e = $ae::FromHandle($h).FindFirst("Descendants", (New-Object System.Windows.Automation.PropertyCondition($ae::AutomationIdProperty, $id)))
    $e.SetFocus(); $e.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($texto)
}
function Foto($nome) {
    [System.Windows.Forms.Cursor]::Position = New-Object System.Drawing.Point(1590, 890); Start-Sleep 1
    $r = New-Object RECT; [Win]::DwmGetWindowAttribute($h, 9, [ref]$r, 16) | Out-Null
    $i = New-Object System.Drawing.Bitmap ($r.R - $r.L), ($r.B - $r.T)
    [System.Drawing.Graphics]::FromImage($i).CopyFromScreen($r.L, $r.T, 0, 0, $i.Size)
    $i.Save("$Saida\foto-$nome.png")
}
Foto "equipamentos"
Pagina "In$([char]0xED)cio"; Start-Sleep 12
Foto "inicio"
Pagina "Ferramentas"
Foto "ferramentas"
Pagina "Diagnosticar"
Carregar "Encontrar o problema"; Start-Sleep 20
Foto "diagnosticar"
Pagina "Patch panels"
Pagina "3: Sala 1 - tomada 3"
Foto "patch-panels"
Pagina "Configurar"
Campo "TextBoxHost" "127.0.0.1"; Campo "TextBoxPort" "2222"; Campo "TextBoxUsername" "admin"; Campo "PasswordBoxPassword" "Ensaio#2026"
Carregar "Conectar"
try { $null = Achar "Criar uma VLAN" $ct::ListItem } catch { Foto "erro"; throw }
Carregar "Diagnosticar o equipamento"; Start-Sleep 6
Abrir "Atribuir endere$([char]0xE7)os IP automaticamente (DHCP)" $ct::ListItem
Foto "configurar"
# Janela pequena e detalhes da ligacao
Pagina "In$([char]0xED)cio"
(Achar "Detalhes da liga$([char]0xE7)$([char]0xE3)o" $ct::Group).GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand(); Start-Sleep 5
[Win]::MoveWindow($h, 60, 20, 1000, 860, $true) | Out-Null; Start-Sleep 1
Foto "verificar-pequena"
$p.CloseMainWindow() | Out-Null
if (-not $p.WaitForExit(20000)) { $p.Kill() }
# Tema escuro
$s = Get-Content "$dados\Settings.json" -Raw -Encoding UTF8 | ConvertFrom-Json
$s.Appearance_Theme = "Navy"
[IO.File]::WriteAllText("$dados\Settings.json", ($s | ConvertTo-Json -Depth 20), $semBom)
$p = Start-Process $Exe "--application:Dashboard" -PassThru
for ($i = 0; $i -lt 60 -and $p.MainWindowHandle -eq 0; $i++) { Start-Sleep 1; $p.Refresh() }
Start-Sleep 12; $p.Refresh(); $h = $p.MainWindowHandle
[Win]::SetForegroundWindow($h) | Out-Null
Foto "verificar-escuro-inicio"
Pagina "Equipamentos"; Foto "verificar-escuro-equipamentos"
Pagina "Ferramentas"; Foto "verificar-escuro-ferramentas"
$p.CloseMainWindow() | Out-Null
if (-not $p.WaitForExit(20000)) { $p.Kill() }
