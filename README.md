# Expedition Pather

Planejador de Grand Expeditions para Path of Exile 2, derivado do POE2Radar (MIT).
Calcula rotas e mostra sugestões no mapa e no cenário, com pesos de runas,
recompensas, preços, bloqueios e alcance dos explosivos.

Baixe o executável ou o ZIP em [Releases](https://github.com/Edubgr/ExpeditionPath/releases/latest).
Execute `ExpeditionPather.exe` em uma pasta com permissão de escrita.
O pacote inclui o runtime .NET; não exige instalação do .NET para jogar.

## Atualizações

A partir da v0.5.1, o programa consulta o último release estável ao abrir e a cada
hora enquanto permanece aberto. Baixa o executável oficial e confere o SHA-256
informado pelo GitHub. Sem conexão, continua funcionando na versão instalada.

Se estiver conectado ao jogo, instala ao fechar; o botão **Atualizar e reiniciar**
permite antecipar a instalação. Se estiver desconectado, instala e reinicia
automaticamente. Mantém uma cópia `.previous` do executável anterior e preserva
as configurações em `%LOCALAPPDATA%\ExpeditionPather`.
Versões anteriores à v0.5.1 precisam baixar esta atualização manualmente uma vez.

## Compilação e releases

Instale o SDK .NET 10 no Windows x64 e execute `COMPILAR.cmd`, ou
`pwsh -File scripts/Package.ps1` para rodar os testes e gerar EXE, ZIP e SHA256SUMS.

Para publicar, incremente `Version` no projeto do aplicativo e envie para `main`.
O GitHub Actions compila e publica automaticamente se a tag dessa versão ainda
não possuir um release. O workflow também pode ser executado manualmente em Actions.

## Limitações atuais

A partir da v0.6.0, os slots dourados são lidos automaticamente. A garantia vale
para as runas nos slots dourados da combinação sugerida; escolha essa combinação
no jogo. Quando a leitura não é confirmada, o programa identifica a estimativa.
Atualizações do jogo podem alterar esses dados. As regras de farm e suas fontes
estão em [FARM_RULES.md](FARM_RULES.md).

## Licença

[MIT](LICENSE). Créditos originais do POE2Radar preservados.
