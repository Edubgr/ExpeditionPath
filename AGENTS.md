# Expedition Pather

O usuário autorizou publicar o código e releases em https://github.com/Edubgr/ExpeditionPath.
Para cada mudança funcional concluída e validada, incremente `Version` em
`src/POE2Radar.ExpeditionOnly/POE2Radar.ExpeditionOnly.csproj`, atualize o changelog
e envie a alteração para `main`. O workflow `release.yml` testa, compila e publica
o executável, ZIP e checksums automaticamente. Verifique o resultado do workflow
e do release antes de informar que a publicação terminou. Não substitua assets de
releases existentes: use uma versão nova.

Validação local: `pwsh -File scripts/Package.ps1`.
Preserve LICENSE e os créditos originais. Não publique bin/obj, ferramentas de
diagnóstico com dumps de memória, caches, preferências pessoais ou credenciais.
Siga [FARM_RULES.md](FARM_RULES.md) para este farm, conforme solicitado pelo usuário.
Na v0.6.0, os slots dourados foram validados no jogo: vetor int na estação +0x40
(separado da âncora +0x3c) e vetor copiado para a linha de receita +0x5f0.
Casos observados: slot 2 e slots 1/4, comparados visualmente às coroas. Preserve
as validações de leitura; quando não houver confirmação, use estimativa explícita.
Corrupção validada no cliente em +0x5c (byte). +0x60 é a receita selecionada,
fixada apenas quando a flag de corrupção é verdadeira. Resolva pelo ID da receita
e use sua sequência de runas lida ao vivo, sem assumir que o catálogo antigo tem
exatamente as mesmas runas. Nunca ofereça escolhas ou rerrolagem após corrupção.
