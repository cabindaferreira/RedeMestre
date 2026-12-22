## Descarregar

- **RedeMestre_Setup_x64.exe**: instalador, a escolha para a maioria das pessoas. Traz o .NET 10 e funciona sem internet.
- **RedeMestre_Portable_x64.zip**: versão portátil, basta extrair e abrir `RedeMestre.exe`.
- **RedeMestre_Setup_x64.msi**: para instalar em vários computadores.

Precisa do Windows 10 22H2 ou posterior (64 bits). A versão portátil e o MSI precisam também do [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0).

Os ficheiros não têm assinatura digital, por isso o Windows pode mostrar um aviso ao abrir. Os códigos para os verificar estão em `SHA256SUMS`.

## Novidades

- **Equipamentos**: inventário da rede, com aviso de equipamentos novos e desligados.
- **Diagnosticar**: encontra problemas de rede do computador, como conflitos de IP, e tem reparações de um clique. Funciona sem internet.
- **Configurar**: tarefas comuns em routers e switches sem escrever comandos, por SSH ou cabo de consola.
- **Patch panels**: o painel desenhado, com as portas livres e as cores das VLANs. Carregue numa porta para ver onde vai dar.
- **Aspecto totalmente novo**: a lista do lado esquerdo deu lugar a seis páginas no topo da janela, com cores claras e outro tipo de letra. Quem preferir escuro muda em Configurações > Aparência.
- **Início**: mostra em que ponto a ligação à internet falha, os avisos e as tarefas mais comuns.
- **Ferramentas**: as 28 ferramentas numa só página, arrumadas pelo que quer fazer, com pesquisa.
- Instalador `.exe` com tudo incluído.

## Antes de usar em equipamentos importantes

A configuração foi testada com MikroTik RouterOS 6 e 7 e com Linux. Cisco e Huawei só foram testados com simuladores, e em HPE/Aruba só foram verificados os comandos gerados. O cabo de consola ainda não foi testado. Guarde uma cópia da configuração antes de mudar alguma coisa.

RedeMestre é uma versão modificada do [NETworkManager](https://github.com/BornToBeRoot/NETworkManager), com a licença GPL v3. O código desta versão está em "Source code", abaixo.
