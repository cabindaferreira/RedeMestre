<div align="center">
  <img alt="RedeMestre" src="Images/RedeMestre_128x128.png" width="128" />
  <h1>RedeMestre</h1>
  <p><b>Gerir, vigiar e diagnosticar redes, num só programa para Windows.</b></p>
</div>

Scanner de IP e de portas, ping contínuo, traceroute, DNS, WiFi, SNMP, firewall, LLDP/CDP e ligações remotas (RDP, SSH, PowerShell, VNC), com perfis por cliente que podem ser cifrados.

## Requisitos

Windows 10 22H2 ou posterior, Windows 11 ou Windows Server, com o .NET 10 Desktop Runtime (x64).

## Compilar

Só em Windows, com o SDK indicado em `Source/global.json`:

```powershell
dotnet restore Source/NETworkManager.sln
dotnet build Source/NETworkManager/NETworkManager.csproj -c Release
```

O workflow `redemestre-windows.yml` corre os testes e cria o instalador e a versão portátil.

## Licença e origem

[GNU GPL v3](LICENSE). O RedeMestre é uma versão modificada do [NETworkManager](https://github.com/BornToBeRoot/NETworkManager), © 2016-2026 BornToBeRoot e [contribuidores](CONTRIBUTORS.md). Modificado desde Dezembro de 2026. Não é um produto oficial desse projecto nem tem o seu apoio.
