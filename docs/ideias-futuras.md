# Backlog de produto — depois do núcleo de regras

18/12/2026: ideias solicitadas pelo diretor para registro e implementação futura, não autorização de execução agora. Não mudam L04–L11 nem o cânone. Ordem e detalhes abaixo são propostas de engenharia, a aprovar quando chegarmos à etapa.

## Encontros preparados e direção de cenas

- Salvar um **modelo de encontro** com mapa/revisão, elenco de personagens, posições e configuração de combate. Definir previamente quais serão controlados pelo mestre, quais serão bots e quais dependem dos jogadores que têm autorização sobre a ficha. Reaproveitar o encontro sem modificar o modelo; HP/Energy/progresso reais não devem ser reiniciados silenciosamente.
- Convites específicos ao encontro, sala de espera, confirmação de presença/prontidão e início da iniciativa quando todos os participantes humanos necessários entrarem, sob controle do mestre. Reconexão e convites recusados/ausentes precisam de tratamento; bots não bloqueiam prontidão. Não duplicar o início da iniciativa. Convite não concede propriedade da ficha.
- Editor de cutscenes por encontro, com trilha de eventos e disparadores aprovados pelo mestre (entrada, rodada, fase, limiar, evento manual). Exemplo do diretor: fusão das três dimensões ao estilo Yhwach, olhos consumindo visualmente o cenário. Efeitos cosméticos e mecânicos separados, sem execução de código arbitrário; pausa/retomada sincronizada, possibilidade de pular animação, segredos e áudio respeitando espectadores. Imagens/animações originais ou licenciadas; nenhuma mídia externa importada nesta etapa.
- Reutilizar arena, catálogo versionado, autorização, mesa, iniciativa e recibos existentes. Bots dependem do futuro controlador automatizado; não criar uma implementação paralela do combate. Primeiro modelo/sala de espera, depois direção de cenas.

## Dualidade como jogo: modo roguelike e laboratório de builds

- Na entrada, escolher entre TTRPG (campanhas e mesa) ou jogo roguelike independente. Criar ficha própria de nível 1, evoluir com combates e escolhas até a conclusão da run. Conceito de progressão, recompensas, derrotas, geração de encontros e dificuldade a definir com o diretor.
- Jogável por pessoas sem mesa e útil para experimentar builds. Permitir cenários repetíveis e comparação controlada de resultados em ambiente de teste. Separar ficha/saldo/recompensas da run das campanhas de TTRPG; não exportar XP ou itens para mesa real por padrão.
- Reutilizar os mesmos motores de ficha, regras, arena, combate, poderes e bots. Um orquestrador de runs separado seleciona conteúdo aprovado, sem liberar segredos da lore ou modificar o motor para forçar balanceamento. Telemetria de builds opcional e isolada da campanha; sementes reproduzíveis para QA quando apropriado.
- Dependências: núcleo de regras homologado, catálogo, bots, encontros preparados e geração de conteúdo. Nenhum MVP autorizado ainda; não desviar do Strahl.
