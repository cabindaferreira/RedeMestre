# Ensaio do modulo Equipamentos num Windows real (usado pelo workflow redemestre-windows.yml).
param([string]$Exe, [string]$Saida)
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms, System.Drawing
$log = "$env:LOCALAPPDATA\RedeMestre\RedeMestre.log"
$dados = "$([Environment]::GetFolderPath('MyDocuments'))\RedeMestre\Settings"

function Janela($p) {
    for ($i = 0; $i -lt 60; $i++) {
        $p.Refresh()
        if ($p.HasExited) { throw "O RedeMestre fechou sozinho (codigo $($p.ExitCode))" }
        if ($p.MainWindowHandle -ne 0) { return [System.Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle) }
        Start-Sleep 1
    }
    throw "A janela nao abriu"
}
function Elemento($p, $nome, $tipo) {
    $c = New-Object System.Windows.Automation.AndCondition(
        (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $nome)),
        (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, $tipo)))
    for ($i = 0; $i -lt 30; $i++) {
        $e = (Janela $p).FindFirst([System.Windows.Automation.TreeScope]::Descendants, $c)
        if ($e) { return $e }
        Start-Sleep 1
    }
    throw "Nao encontrei '$nome'"
}
function Clicar($p, $nome, $tipo = [System.Windows.Automation.ControlType]::Button) {
    $e = Elemento $p $nome $tipo
    # Botao com icone: o nome esta no texto dentro do botao
    while ($e.Current.ControlType -ne [System.Windows.Automation.ControlType]::Button) { $e = [System.Windows.Automation.TreeWalker]::RawViewWalker.GetParent($e) }
    $e.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
}
function Captura($nome) {
    $s = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $i = New-Object System.Drawing.Bitmap $s.Width, $s.Height
    [System.Drawing.Graphics]::FromImage($i).CopyFromScreen(0, 0, 0, 0, $i.Size)
    $i.Save("$Saida\$nome.png")
}
function Fechar($p) {
    $p.CloseMainWindow() | Out-Null
    if (-not $p.WaitForExit(20000)) { $p.Kill(); throw "Nao fechou" }
}

trap { Captura "erro"; break }

Set-DisplayResolution -Width 1600 -Height 900 -Force

# 1. Primeiro arranque: cria as definicoes
$p = Start-Process $Exe -PassThru
Clicar $p "Continue"
Start-Sleep 5
Fechar $p
if (-not (Test-Path "$dados\Settings.json")) { throw "Settings.json nao foi criado" }

# 2. Definicoes em portugues, inventario de exemplo
$s = Get-Content "$dados\Settings.json" -Raw -Encoding UTF8 | ConvertFrom-Json
$nomes = @($s.General_ApplicationList | ForEach-Object { $_.Name })
if ($nomes -notcontains "Inventory") { throw "O modulo nao esta na lista de ferramentas" }
$s | Add-Member Localization_CultureCode "pt-BR" -Force
$s | Add-Member Inventory_ScanRange "1.1.1.1; 1.0.0.1; 203.0.113.9" -Force
$semBom = New-Object System.Text.UTF8Encoding($false)
[IO.File]::WriteAllText("$dados\Settings.json", ($s | ConvertTo-Json -Depth 20), $semBom)
$agora = (Get-Date).AddDays(-1).ToString("yyyy-MM-ddTHH:mm:ss")
$inv = @{ FormatVersion = 1
    Devices = @(
        @{ Name = "Router principal"; IPAddress = "192.168.1.1"; MACAddress = "00:11:22:33:44:01"; Vendor = "Cisco"; Type = "Router"; Location = "Sala de TI"; IsAuthorized = $true; AlertWhenOffline = $true; Status = "Online"; FirstSeen = $agora; LastSeen = $agora },
        @{ Name = "Exemplo desligado"; IPAddress = "203.0.113.9"; Type = "Server"; IsAuthorized = $true; AlertWhenOffline = $true; Status = "Online"; FirstSeen = $agora; LastSeen = $agora })
    PatchPorts = @(
        @{ Panel = "Painel A"; Port = "10"; Outlet = "Sala 2"; Switch = "SW-01"; SwitchPort = "Gi0/10"; VLAN = "20" },
        @{ Panel = "Painel A"; Port = "2"; Outlet = "Rececao"; Switch = "SW-01"; SwitchPort = "Gi0/2"; VLAN = "10" }) }
[IO.File]::WriteAllText("$dados\Inventory.json", ($inv | ConvertTo-Json -Depth 5), $semBom)

# 3. Abre o modulo e analisa
$p = Start-Process $Exe "--application:Inventory" -PassThru
$null = Elemento $p "Verificar" ([System.Windows.Automation.ControlType]::Button)
Start-Sleep 3
Captura "equipamentos-1"
Clicar $p "Verificar"
Start-Sleep 30
Captura "equipamentos-2"
$d = (Get-Content "$dados\Inventory.json" -Raw -Encoding UTF8 | ConvertFrom-Json).Devices
$d | Select-Object Name, Hostname, IPAddress, Status, Type, IsAuthorized | Format-Table | Out-String | Write-Host
if (($d | Where-Object IPAddress -eq "1.1.1.1").Status -ne "Online") { throw "1.1.1.1 nao foi encontrado" }
if (($d | Where-Object IPAddress -eq "1.1.1.1").IsAuthorized) { throw "1.1.1.1 devia ser novo" }
if (($d | Where-Object IPAddress -eq "203.0.113.9").Status -ne "Offline") { throw "203.0.113.9 devia estar desligado" }
if (($d | Where-Object IPAddress -eq "192.168.1.1").Status -ne "Online") { throw "192.168.1.1 nao fazia parte da analise" }

# 4. Dialogo e patch panels
Clicar $p "Adicionar equipamento..." ([System.Windows.Automation.ControlType]::Text)
Start-Sleep 2
Captura "equipamentos-3-adicionar"
Clicar $p "Cancelar"
Start-Sleep 1
Clicar $p "Patch panels"
Start-Sleep 2
# Porta livre: abre o registo ja com o painel e a porta
Clicar $p "7: Livre"
Start-Sleep 2
Captura "equipamentos-4-porta-livre"
Clicar $p "Cancelar"
Start-Sleep 1
Clicar $p "10: Sala 2"
Start-Sleep 1
Captura "equipamentos-4-patch"

# 5. Diagnostico deste computador
function Separador($p, $nome) {
    Clicar $p $nome
    Start-Sleep 1
}
function Campo($p, $propriedade, $valor, $texto) {
    $c = New-Object System.Windows.Automation.PropertyCondition($propriedade, $valor)
    # A etiqueta tem o mesmo nome do campo
    $e = (Janela $p).FindAll([System.Windows.Automation.TreeScope]::Descendants, $c) | Where-Object { $_.Current.ControlType -ne [System.Windows.Automation.ControlType]::Text } | Select-Object -First 1
    if (-not $e) { throw "Nao encontrei o campo '$valor'" }
    if ($e.Current.ClassName -eq "NumericUpDown") {
        $e = $e.FindFirst([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Edit)))
    }
    # O valor e aceite quando o campo perde o foco
    $e.SetFocus()
    $e.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($texto)
}
$id = [System.Windows.Automation.AutomationElement]::AutomationIdProperty
$nomeDe = [System.Windows.Automation.AutomationElement]::NameProperty
Separador $p "Diagnosticar"
Clicar $p "Encontrar o problema"
Start-Sleep 20
Captura "diagnosticar"

# 6. Configurar um switch Cisco (simulado)
Separador $p "Configurar"
Captura "configurar-1"
Campo $p $id "TextBoxHost" "127.0.0.1"
Campo $p $id "TextBoxPort" "2222"
Campo $p $id "TextBoxUsername" "admin"
Campo $p $id "PasswordBoxPassword" "Ensaio#2026"
Clicar $p "Conectar"
$null = Elemento $p "Criar uma VLAN" ([System.Windows.Automation.ControlType]::ListItem)
Clicar $p "Diagnosticar o equipamento" ([System.Windows.Automation.ControlType]::Text)
Start-Sleep 6
Captura "configurar-2-diagnostico"
(Elemento $p "Porta para computador, impressora ou telefone (VLAN)" ([System.Windows.Automation.ControlType]::ListItem)).GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
Start-Sleep 1
Campo $p $nomeDe "Porta / interface" "GigabitEthernet0/1"
Campo $p $nomeDe "N$([char]0xFA)mero da VLAN (1-4094)" "20"
Start-Sleep 1
Captura "configurar-3-tarefa"
Clicar $p "Aplicar no equipamento"
Start-Sleep 2
Captura "configurar-4-confirmar"
# Confirmacao: o ultimo botao com o mesmo nome esta na janela de aviso
$botoes = (Janela $p).FindAll([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition($nomeDe, "Aplicar no equipamento")))
$botoes | Where-Object { $_.Current.IsEnabled -and $_.Current.ControlType -eq [System.Windows.Automation.ControlType]::Button } | Select-Object -Last 1 | ForEach-Object { $_.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() }
Start-Sleep 6
Captura "configurar-5-feito"

# 7. Todas as ferramentas abrem e voltam a pagina das ferramentas
Separador $p "Ferramentas"
Captura "ferramentas"
$botao = [System.Windows.Automation.ControlType]::Button
$condicao = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, $botao)
$fora = "In$([char]0xED)cio", "Equipamentos", "Diagnosticar", "Configurar", "Patch panels", "Ferramentas"
$ferramentas = @((Janela $p).FindAll([System.Windows.Automation.TreeScope]::Descendants, $condicao) | Where-Object { $_.Current.BoundingRectangle.Width -gt 200 -and $_.Current.Name -and $fora -notcontains $_.Current.Name } | ForEach-Object { $_.Current.Name })
Write-Host "Ferramentas: $($ferramentas -join ', ')"
if ($ferramentas.Count -ne 28) { throw "Esperava 28 ferramentas, encontrei $($ferramentas.Count)" }
foreach ($f in $ferramentas) {
    # O Windows pede autorizacao de localizacao ao abrir o Wi-Fi
    if ($f -eq "Wi-Fi") { continue }
    Clicar $p $f
    Start-Sleep 2
    $null = Elemento $p $f ([System.Windows.Automation.ControlType]::Text)
    Captura "ferramenta-$([array]::IndexOf($ferramentas, $f) + 1)"
    Clicar $p "Todas as ferramentas" ([System.Windows.Automation.ControlType]::Text)
    Start-Sleep 1
}
# Definicoes e regresso pela barra de cima
Clicar $p "Configura$([char]0xE7)$([char]0xF5)es"
Start-Sleep 3
Captura "definicoes"
Separador $p "In$([char]0xED)cio"
Start-Sleep 12
Captura "inicio"
$null = Elemento $p "Encontrar o problema" $botao
Fechar $p
if (-not (Get-ChildItem "$dados\DeviceBackups\*.txt" | Select-String "hostname SW-ENSAIO")) { throw "Sem copia da configuracao" }
$enviado = Get-Content "$Saida\cisco.log"
if ($enviado -notcontains "switchport access vlan 20" -or $enviado -notcontains "write memory") { throw "O switch nao recebeu a configuracao" }

Copy-Item $log "$Saida\RedeMestre.log"
$erros = @(Select-String -Path $log -Pattern " (ERROR|FATAL) |BindingExpression|XamlParse")
$erros | Select-Object -First 20 | ForEach-Object { Write-Host "LOG: $($_.Line)" }
Write-Host "Equipamentos: ensaio concluido, $($erros.Count) erros no registo"
