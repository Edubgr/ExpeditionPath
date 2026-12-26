# Referência permanente deste farm

O usuário pediu que este planejador siga o farm do Fubgun, sem focar apenas na Opulent.

- Vídeo indicado pelo usuário: https://www.youtube.com/watch?v=dhq32DLp5wM
- Resumo específico consultado nesta implementação: https://exilesbase.com/blog/poe2-expedition-farm-1-0
- Outra síntese consultada: https://exile.codex-wiki.com/guides/how-i-farmed-over-1-000-divines-full-expedition-juicing/
- Não foi possível obter o texto das legendas públicas nesta sessão. Não diga que
  todo o vídeo foi assistido/analisado diretamente; as regras abaixo usam o resumo
  desse vídeo e as preferências confirmadas pelo usuário.

## Prioridades

- SS: Opulent. S: Power, Death e Bond. A: Time, Oath e Rebirth.
- Preserve os pesos editados pelo usuário. Os números do programa são heurísticos,
  não pesos oficiais divulgados pelo criador.
- Leia as coroas/slots de propagação. Uma runa boa no slot dourado da combinação
  sugerida merece mais prioridade no início que uma mera candidata da receita.
- A prioridade de garantia aplica-se a todas as runas do preset, não só à Opulent.
- Runas repetidas não recebem repetidamente o bônus de propagação; contabilize
  individualmente cada runa em um remnant com vários slots dourados.
- Runas úteis cedo; monólitos de 7+ slots preferencialmente no final.
- Baús Currency aproveitam o orçamento restante depois dos monólitos desejados
  (preferência adicional explícita do usuário, multiplicador ajustável).

## Rerrolagem/corrupção

- Preserve boas runas, inclusive em remnants pequenos.
- Preserve recompensas de pelo menos 1 div e Very Rare Unique. Rare Unique, Unique Belt e 5x Random Currency têm somente peso baixo (preferência posterior explícita do usuário).
- Preserve 7+ slots para o final.
- Sugira rerrolar remnants de até 5 slots sem boa runa e sem recompensa protegida.
- Todas as opções bloqueadas também justificam considerar rerrolagem, enquanto o remnant ainda não estiver corrompido.
- Depois de corromper, a receita é imposta: leia o identificador e as runas reais
  da receita fixada. Nunca pontue uma alternativa indisponível nem sugira outra
  escolha ou nova corrupção; receita não identificada deve ficar explícita.
- Não invente ganho esperado nem garanta o resultado aleatório. Se faltar leitura
  de slots, receitas ou preço necessário, mostre o motivo e aguarde.
- Ao mudar runas/slots/coroas após rerrolagem, recalcule a rota inteira e avise
  para reposicionar explosivos, conforme preferência explícita do usuário.

## Propagação e repetições

- A imagem enviada pelo usuário é da opção de 25% de chance de um modificador
  adicional, não 25% por runa. Os slots dourados lidos do cliente prevalecem;
  não some outra chance adicional a um resultado já mostrado nas coroas.
- Se uma runa já foi confirmada no prefixo da rota, sua relevância marginal de
  propagação é zero; o efeito continua presente nos remnants posteriores.
- Nas leituras sem confirmação, acumule a probabilidade e reduza a relevância
  de novas tentativas. O fallback assume seleção uniforme de um slot base e
  chance de 25% de mais um slot distinto, explicitamente uma estimativa.
- A seleção conjunta de receita e rota pode escolher outra runa útil depois que
  a preferida já foi obtida. Uma receita corrompida continua fixa.
- Os números dos pesos são de prioridade, não previsões de lucro.

## Apresentação

- Tema escuro e overlay discreto por padrão: rota completa, um círculo na próxima bomba.
- No mapa, mostrar o preço de cada remnant e indicação curta de Corromper/Corrompido.
- Detalhes e ajustes avançados opcionais; mensagens extensas ficam no aplicativo.

## Baús Currency

- Diferenciar normal (`RewardChestCurrency`) e dourado (`RewardChestCurrencyRare`) pelo ID do ícone do cliente, observado ao vivo nos dois tipos.
- O modelo `ChestCurrency.ao` é igual e não serve para distinguir a qualidade.
- Dourado recebe multiplicador de prioridade configurável (padrão ×3, heurístico, sem prometer valor de mercado).
- Qualidade desconhecida mantém peso base; não atribuir bônus dourado por suposição.

## Expedition comum e múltiplos encontros no mapa

- Suportar mapas e Grand Expedition. Cada detonador é uma identidade independente na instância da área.
- Não misturar contadores, bombas, alvos, conclusão ou rota de dois detonadores.
- O cliente ainda não fornece ao leitor um vínculo nativo alvo/encontro: associar espacialmente ao detonador descoberto mais próximo, omitindo a divisa ambígua. Essa associação é uma estimativa; outro detonador ainda não descoberto pode exigir nova divisão.
- Selecionar por proximidade com histerese; preservar o encontro durante a colocação de bombas até remoção/detonação. Ao retornar a um encontro, restaurar seu leitor e rota.
- Após detonar, continuar procurando outros encontros no mesmo mapa; trocar de área limpa todas as identidades.
- Expedition comum usa os pesos de runic de mapa, os buffs tradicionais de remnants e as restrições de imunidade selecionadas. Regras de receita/corrupção exigem dispositivos de runas realmente presentes.
