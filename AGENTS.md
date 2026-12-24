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
Não alegue detecção automática de slot dourado até validá-la no jogo; a v0.5.1
ainda depende da confirmação manual desse slot.
