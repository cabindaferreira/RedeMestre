<div align="center">
  <img alt="RedeMestre" src="Images/RedeMestre_128x128.png" width="128" />
  <h1>RedeMestre</h1>
  <p><b>Gerir, vigiar e diagnosticar redes, num só programa para Windows.</b></p>
</div>

Scanner de IP e de portas, ping contínuo, traceroute, DNS, WiFi, SNMP, firewall, LLDP/CDP e ligações remotas (RDP, SSH, PowerShell, VNC), com perfis por cliente que podem ser cifrados.

## Descarregar

**[Descarregar o RedeMestre para Windows (.exe)](https://github.com/cabindaferreira/RedeMestre/releases/latest/download/RedeMestre_Setup_x64.exe)**

O instalador traz tudo o que é preciso e funciona sem internet.

Outras formas, que precisam do [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0) já instalado:

- [Versão portátil (ZIP)](https://github.com/cabindaferreira/RedeMestre/releases/latest/download/RedeMestre_Portable_x64.zip): extrair e abrir `RedeMestre.exe`
- [Pacote MSI](https://github.com/cabindaferreira/RedeMestre/releases/latest/download/RedeMestre_Setup_x64.msi), para instalar em vários computadores

[Todas as versões e novidades](https://github.com/cabindaferreira/RedeMestre/releases)

## Início

Mostra em que ponto a ligação à internet falha, os avisos e as tarefas mais comuns.

![Página inicial com o caminho até à internet e os avisos](Images/Fotos/inicio.png)

## Equipamentos

Inventário da rede, com aviso de equipamentos novos e desligados.

![Lista de equipamentos com estado, endereço, fornecedor e localização](Images/Fotos/equipamentos.png)

## Diagnosticar

Encontra o problema de rede do computador, explica como o resolver e tem reparações de um clique. Funciona sem internet.

![Diagnóstico com um conflito de endereço IP e os botões de reparação](Images/Fotos/diagnosticar.png)

## Configurar

Liga-se ao router ou switch por SSH ou cabo de consola e faz as tarefas comuns sem escrever comandos: VLANs, DHCP, rotas, portas, cópia da configuração.

![Tarefas e problemas encontrados num switch Cisco](Images/Fotos/configurar.png)

## Patch panels

Que tomada está ligada a que porta do switch. Carregue numa porta do painel para ver onde ela vai dar.

![Painel desenhado com as portas, as VLANs e a tabela das ligações](Images/Fotos/patch-panels.png)

## Ferramentas

As outras ferramentas numa só página, com pesquisa.

![Página com as ferramentas em quatro grupos](Images/Fotos/ferramentas.png)

As fotos usam dados de exemplo e um switch simulado.

## Requisitos

Windows 10 22H2 ou posterior, Windows 11 ou Windows Server, de 64 bits. O .NET 10 Desktop Runtime vem no instalador `.exe`.

## Compilar

Só em Windows, com o SDK indicado em `Source/global.json`:

```powershell
dotnet restore Source/NETworkManager.sln
dotnet build Source/NETworkManager/NETworkManager.csproj -c Release
```

O workflow `redemestre-windows.yml` corre os testes e cria o instalador e a versão portátil.

## Licença e origem

[GNU GPL v3](LICENSE). O RedeMestre é uma versão modificada do [NETworkManager](https://github.com/BornToBeRoot/NETworkManager), © 2016-2026 BornToBeRoot e [contribuidores](CONTRIBUTORS.md). Modificado desde Dezembro de 2026. Não é um produto oficial desse projecto nem tem o seu apoio.

Tipo de letra: [Figtree](https://github.com/erikdkennedy/figtree), com a SIL Open Font License 1.1.
