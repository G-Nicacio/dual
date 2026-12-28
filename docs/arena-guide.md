# Preparar e usar a arena da fase 06

Comece com PostgreSQL local e `./scripts/dev.ps1 migrate`. A migração 007 acrescenta apenas estado opcional; mapas e capacidades não são criados automaticamente. Inicie API/web pelos comandos do README.

1. Em **Combate**, prepare o encontro e suas fichas com recursos inicializados. A fase 05 continua definindo ataques, custos, condições e reações. Conclua distribuição ou registre ressalva explícita para conteúdo pendente.
2. Abra **Arena → Preparar ou editar arena (mestre)** e use **Criar mapa novo**. Ele nasce em volta de quem está no encontro. Ajuste nome, tamanho, paredes, coberturas e terreno, com a prévia desenhada, revise e confirme. Um mapa salvo não muda: **Mudar** abre a versão seguinte. O **Modo avançado** traz o JSON, com resolução, gatilhos e outros campos fora do formulário.
3. Em **Os personagens no mapa**, escolha o mapa, confira tamanho e movimento de cada participante e se todos sabem onde ele está. Os tamanhos iniciais são ponto de partida, não valores canônicos. Marcar Voar usa a capacidade racial preparada na ficha, quando existe. Revise e abra a arena. Cada um precisa caber inteiro, sem sobreposição.
4. Confirme a iniciativa em **Combate**. Na arena, selecione o ator controlado, modo e destino (clique ou X/Y/Z pelo teclado). Pan/zoom alteram apenas a apresentação. A régua mede distância direta XYZ; o custo da rota considera terreno e restrições.
5. **Revisar trajeto** calcula A* no servidor. **Mostrar região alcançável** calcula Dijkstra. Confira o caminho no mapa da confirmação, coordenadas, custo e riscos conhecidos. Escape cancela a prévia sem comando. Confirme uma vez; o recibo impede repetição do movimento se a resposta se perder.
6. Para aproximar e atacar, selecione **Ataque da arena** e **Alvo localizado**. O servidor procura uma posição válida de ataque, respeitando alcance e trajetória. Já em alcance exige movimento zero. Se o orçamento não bastar, o ataque não é gasto; aproximação parcial é uma opção separada e explicitamente confirmada.
7. Uma oportunidade pausa na fronteira de alcance. Responda no painel de reação integrado; após resolvê-la, **Revisar continuação** calcula da posição e estado atuais. A continuação exige nova confirmação. Reconexão conserva a janela e o trajeto. Imobilização/morte cancela o restante; dano e movimento já executados permanecem. Cancelar trajeto também conserva o que ocorreu.
8. O mestre pode criar/retirar obstáculos dinâmicos e posicionar tokens com prévia/justificativa. Criar uma muralha sobre um token é recusado. Muralha criada/destruída invalida a rota anterior; o servidor não toma outra rota sem consentimento. Edição excepcional de posicionamento é distinta de movimento voluntário e não gera oportunidade.

Se um custo autorizado mudar durante a janela, a resposta recebe `combat_cost_changed`, sem cobrar/rolar. O mestre cancela a resolução pendente em **Combate → Arbitragem e encerramento**; o ator revisa e confirma o novo plano. Prévia aberta também é invalidada por mudança dos recursos conhecidos. Políticas energéticas fixadas durante o encontro continuam protegidas; esta correção não autoriza reescrevê-las.

Ataques mentais aprovados já no alcance podem resolver com movimento zero mesmo sob Agarrado ou Paralisado; os demais requisitos e custos continuam validados. A oportunidade oferece somente os golpes que cruzaram o próprio alcance no ponto de pausa. Sair do alcance de uma adaga enquanto permanece no de uma lança não autoriza usar a lança nessa janela. A escolha persiste após reconexão. Em uma janela antiga da arena sem registro dos golpes elegíveis, escolha **Sem reação** e revise a continuação.

## Formato e aprovação

A aproximação parcial termina no último ponto da rota que cabe no orçamento **e permite parar legalmente**, com o custo desse prefixo. Atravessar um aliado não permite terminar sobre ele; se nenhum ponto posterior à origem for uma parada válida dentro do orçamento, a prévia mostra movimento zero.

Ao arrastar, o planejador considera também os corpos percebidos de quem é puxado, conservando suas posições relativas. Passagem, limites e ocupação final precisam ser válidos para todos; um corredor que só comporta quem puxa não autoriza a rota. A região alcançável usa as mesmas verificações. A execução revalida na cena completa, inclusive os destinos dos arrastados. Uma interrupção por informação oculta conserva apenas o trecho até a última parada legal para todos, com custo correspondente, sem revelar a identidade do bloqueio. O custo duplo do arrasto permanece o da regra existente.

Exemplo **sintético** de definição. Substitua fontes/valores pelo cenário aprovado; números do exemplo não definem cânone.

```json
{
  "id": "mapa-sintetico",
  "version": "1",
  "name": "Cena de teste",
  "source": "Aprovação explícita do mestre",
  "bounds": {
    "minimum": { "x": -10, "y": -10, "z": 0 },
    "maximum": { "x": 30, "y": 20, "z": 10 }
  },
  "settings": { "resolution": 0.5, "tolerance": 0.00001, "maximumNodes": 100000 },
  "entities": [{
    "id": "parede-1",
    "name": "Parede sintética",
    "source": "Fixture",
    "position": { "x": 5, "y": 5, "z": 0 },
    "body": { "width": 1, "depth": 3, "height": 2 },
    "blocksMovement": true,
    "blocksVision": true,
    "blocksEffect": true,
    "public": true
  }]
}
```

Posição é centro X/Y e base Z; largura/profundidade/altura em metros. A colisão é AABB, independente de sprite. Terreno atravessável deve ter `blocksMovement=false`; para também deixar visão/efeito livres, configure os respectivos flags. `terrainMultiplier=2` representa terreno difícil no baseline. `coverBonus` aceita 0, 2 ou 5; bloqueio de efeito representa cobertura total. Integridade zero ou `active=false` desativa o volume. Campos completos em `src/Dualidade.Domain/Spatial.cs`.

Perfil de navegação por participante, com ID real da ficha:

```json
{
  "characterId": "ID_REAL_DA_FICHA",
  "body": { "width": 0.5, "depth": 0.5, "height": 1 },
  "modes": [0],
  "source": "Dimensões e movimento aprovados pelo mestre",
  "publicPosition": false
}
```

Modos: caminhar=0, voar=1, escalar=2, nadar=3. Caminhar conserva Z e precisa de chão/apoio contínuo; voo respeita os volumes e o teto. Escalar/nadar precisam de volume pertinente com `terrainMode` correspondente e permissão no perfil. Não há salto universal calculado pela proposta ainda pendente.

`publicPosition` concede posição apenas a quem já pode ver a ficha. `positionKnownToCharacters` identifica conhecimento explícito; `visionRange` habilita visão ordinária aprovada, sujeita a volumes de visão e condições. Ficha pública não concede posição automaticamente. `publicThreatRange` é um alcance de risco conhecido, declarado para a prévia; não revela ataques secretos. Metadados/fonte e capacidades de outros controladores ficam fora da projeção.

`intangibleObstacleIds` permite ignorar somente obstáculos autorizados para passagem. Não remove bloqueio de efeito por consequência. `teleportRange`, `teleportCost` (movimento), `teleportActionCost` (principal=0, bônus=1, livre=2) e `teleportEnergyPolicyIds` são uma capacidade genérica explicitamente aprovada. Sem esses parâmetros, teleporte fica indisponível. Destino deve ser legal, não abre oportunidade e pode ativar áreas no destino. Não cria poder canônico, não transporta agarrados automaticamente e não entra no grafo comum.

Gatilho opcional de entidade: `trigger={id,source,condition?,damage?,once,known}`. Condição usa o contrato da fase 05; dano contém parcelas tipadas do mesmo impacto. `known=true` autoriza seu risco na prévia de uma entidade percebida. `public=false` ou conhecimento ausente conserva o elemento oculto. Não há scripts de usuário.

## Contrato técnico e limites

A intangibilidade reservada de outro participante não altera sua prévia de arrasto. O servidor usa capacidades conhecidas dos perfis sob seu controle; o mestre conhece os perfis completos. A execução sempre verifica a situação autoritativa, sem publicar capacidades ocultas.

`CampaignAction.Arena=21`, payload `arenaChange`. Ações: salvar definição=0, abrir instância=1, adicionar/alterar elemento=2, retirar elemento=3, posicionar pelo mestre=4, mover=5, mover+atacar=6, continuar=7, cancelar=8, teleporte aprovado=9. Jogador só planeja/executa/cancela pelo ator sob seu controle; não envia perfil, custo, rota, dados ou identidade de usuário como autoridade.

Prévia: `POST /api/campaigns/{id}/arena-preview`. Confirmar: `/commands`, usando o `planFingerprint` devolvido pela prévia e a revisão da arena do destinatário (revisão da campanha para mestre). Região alcançável: `GET /api/campaigns/{id}/arena-reachable/{character}?mode=0`. Autorização é revalidada antes de replay. Com arena vinculada, ataque/movimento diretos do endpoint de combate são recusados para todos os controladores.

Busca tem orçamento técnico configurável. Um mapa excessivamente detalhado pode atingir esse limite e pedir ajuste; não confirma percurso incompleto como sucesso. O cache considera cena percebida e perfil; alterações ocultas não alteram a prévia/revisão do jogador. A execução pode parar por circunstância não percebida, com descrição genérica e estado autorizado atualizado.

Limites deliberados: volumes retangulares alinhados aos eixos, raio entre centros para visão/efeito, sem física contínua, gravidade/dano de queda automáticos ou salto/Przeskok sem política aprovada. Tamanhos, visão e capacidades são dados, não deduções de raça/talento ausente. Manifestações canônicas, controle multiplayer adicional da fase 07, bots e gerador permanecem nas fases correspondentes.

Verificação completa: `./scripts/verify.ps1 -RequireDatabase -EndToEnd`, com as variáveis de banco descartável e seed do README. Decisões/benchmark: [ADR 0008](decisions/0008-spatial-navigation.md). Evidências: [progresso](progress.md). Ao concluir, parar para QA; não iniciar fase 07 sem novo aceite.
