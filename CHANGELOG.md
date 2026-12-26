# Histórico

## 0.6.3

- Habilita Expedition comum nos mapas, com cálculo automático para monstros, baús e remnants tradicionais, além da Grand Expedition.
- Identifica cada detonador do mapa separadamente; contador, leitura, rota e estado de conclusão ficam isolados por encontro.
- Seleciona o encontro por proximidade com histerese e mantém o encontro atual durante a colocação de explosivos.
- Continua procurando outros encontros após a detonação, sem pausar o mapa inteiro.
- Separa alvos por proximidade aos detonadores descobertos; a associação é estimada e alvos equidistantes são omitidos. Descobrir outro detonador revisa a divisão e limpa rotas incompatíveis.

## 0.6.2

- Distingue baús Currency normais e dourados pelo ID do ícone lido do cliente, validado ao vivo; o modelo Animated é igual nos dois tipos.
- Dourados recebem prioridade adicional de ×3 por padrão, ajustável em Pesos dos alvos, aplicada também aos objetivos de busca.
- Mantém o peso base em leituras sem qualidade confirmada e preserva perfis antigos.
- Detalhes da rota informam quantos baús Currency dourados serão cobertos.

## 0.6.1

- Overlay simplificado mostra a rota inteira no mapa e no cenário; mantém apenas o círculo da próxima bomba.
- Preços no mapa ativados por padrão para todos os remnants visíveis, sem limite de três etiquetas.
- Etiquetas pequenas em uma linha: preço e indicação de Corromper ou Corrompido; preço acompanha a receita escolhida pela rota.

## 0.6.0

- Detecta o estado já corrompido e avalia somente a receita imposta pelo cliente, sem sugerir escolhas indisponíveis ou nova corrupção.
- Tema escuro e ajustes avançados recolhidos; overlay discreto com próximas três posições e um círculo.
- Leitura automática de um ou mais slots dourados, validada no jogo, na estação e no painel de receitas.
- Relevância marginal de propagação por runa: após confirmação, repetições não recebem bônus; tentativas não confirmadas têm relevância decrescente.
- Seleção de receitas considera o prefixo da rota e pode priorizar uma runa diferente após obter a anterior.
- Rare Unique, Unique Belt e 5x Random Currency têm peso secundário baixo; Very Rare Unique conserva a superprioridade.
- Runas garantidas são contabilizadas individualmente e sem bônus duplicado por repetição.
- Corrupção/rerrolagem passa a seguir regras de tamanho, runas úteis, recompensas protegidas e qualidade da leitura, com motivo visível.
- Referência permanente do farm registrada em FARM_RULES.md com o vídeo indicado pelo usuário.

## 0.5.5

- Adiciona baús Currency aos objetivos de busca e aumenta sua prioridade após cobrir os monólitos desejados (×3 editável).
- A construção inicial passa a procurar objetivos úteis além dos primeiros oito, em vez de preencher cedo com passos aleatórios.
- Separa os pesos estimados de raridade de itens de monstros e de baús; exibe a coleta de Currency na lista de passos.
- Rotas com pontuação equivalente passam a preferir o menor comprimento de cabo.
- Revisa a ordem por inversão de trechos e deslocamento de bombas para remover voltas desnecessárias.
- Cada troca preserva a pontuação das prioridades e valida novamente alcance, terreno e áreas bloqueadas.
- Reserva parte do tempo de busca para a revisão final da rota.

## 0.5.4

- Mantém o total confirmado de explosivos durante a colocação; bombas fora da lista de entidades ativas não reduzem o orçamento.
- Colocar bombas e descobrir novos alvos não troca automaticamente uma rota em execução.
- Mudanças reais de runas/geometria e o botão Calcular continuam permitindo revisar a rota inteira.
- Mede alcance observado apenas com a cadeia completa de bombas e preserva o último alcance lido do cliente durante falhas breves.

## 0.5.3

- Corrige o sumiço da rota ao recalcular por mudança no total, alcance ou raio das bombas.
- Mantém uma única prévia cinza tracejada, com aviso para aguardar, até a rota nova ficar pronta.
- Recálculos de rotas invalidadas não aguardam a estabilização da descoberta de novos alvos.
- O diagnóstico informa os valores de geometria antes/depois da invalidação.

## 0.5.2

- Falhas transitórias na leitura da área não apagam mais a rota calculada.
- Falha de leitura do mapa não é interpretada como fechamento do mapa.
- Mantém o último quadro por até 500 ms e recupera a exibição na próxima leitura válida.
- Restaura periodicamente a posição dos overlays sobre o jogo sem ativar suas janelas.
- Leitura incompleta da runa não é tratada como mudança confirmada do monólito.

## 0.5.1

- Consulta e download automático de novos releases estáveis do GitHub.
- Verificação SHA-256, instalação após fechar o jogo conectado ao planejador e reinício do aplicativo.
- Backup do executável anterior e preservação das configurações.
- Publicação automática de EXE, ZIP e checksums pelo GitHub Actions.

## 0.5.0

- Pesos negativos e bloqueios por runa, incluindo Ward.
- Cálculo de alcance considerando desvios pelo terreno.
- Quantidade dinâmica de explosivos e limite manual de bombas.
- Rotas no mapa e no cenário, preços e prioridades de recompensas.
