# ADR 0008 — Arena, percepção e navegação autoritativa

15/12/2026. Fase 05 e sua correção de escudos aceitas pelo diretor; somente fase 06 autorizada. Fase 07 depende de novo aceite. Commits locais em português; sem push/deploy.

## Geometria e parâmetros P18

O servidor usa volumes AABB alinhados aos eixos, em metros. X/Y indicam o centro do footprint retangular e Z a base; largura, profundidade e altura são dados explícitos aprovados pelo mestre para cada token/obstáculo. Arte não define colisão. Dimensões não são deduzidas de raça ou retrato. Nesta versão, linhas de visão/efeito ligam centros dos volumes; cada elemento declara separadamente passagem, visão e efeito. Cobertura declarada de +2/+5 soma à defesa se a linha de efeito permanece livre. Cobertura total usa bloqueio de efeito.

São parâmetros técnicos versionados do mapa: resolução, tolerância e orçamento de busca. A tolerância proposta é 0,00001 m, confirmada junto da definição. Paredes/entidades bloqueantes não podem ser atravessadas; destino deve acomodar o volume inteiro nos limites e não sobrepor outro token. Aliados de equipe explicitamente declarada permitem trânsito, conservando a proibição de terminar sobre eles. Contato diagonal de quina é rejeitado conservadoramente. Tokens em altitude usam seu volume completo; teto limita a altura máxima da parte superior.

AABB e raio entre centros são escolhas de engenharia iniciais para P18; não congelam anatomia, tamanhos canônicos, percepção sobrenatural ou balanceamento. Dimensões e modos continuam dados do mestre. Saltos e Przeskok conservam suas políticas pendentes/próprias: não foi ativada a proposta FOR/10/FOR/20 como regra universal.

## Busca compartilhada

`SpatialService` valida volumes, segmentos, raios e custos. `NavigationService` usa A* em malha invisível (8 vizinhos no plano; 26 quando o modo permite Z) e Dijkstra para região alcançável. `ArenaRules.Plan` é o planejador compartilhado de movimento/ataque. A UI nunca envia uma rota como autoridade.

Distância é euclidiana XYZ, com custo integrado por trechos de terreno. As fronteiras são calculadas por interseção de segmento/volume. Terrenos sobrepostos usam o maior multiplicador local; fatores de deslocamento do ator e do modo são aplicados uma vez. Caminhar conserva Z; escalar/nadar exigem volumes pertinentes aprovados e usam o custo baseline correspondente. Voo exige modo explícito, respeita teto e obstáculos tridimensionais.

Caminhar acima do chão exige apoio contínuo em topo de volume sólido que comporte o footprint. Trocar de modo não concede voo implícito. Dijkstra restringe 0 HP e condições impeditivas à posição atual.

A* procura o conjunto de destinos de onde alcance entre volumes e trajetória são válidos, sem caminhar até o centro do alvo. A heurística usa distância restante até esse conjunto, com custo mínimo 1 e fatores >=1; não superestima. Posições iniciais/finais fora da malha conectam-se por segmentos validados. Já no alcance com trajetória válida produz caminho zero. Caminho completo insuficiente não executa; aproximação parcial precisa de confirmação e deixa de incluir o ataque.

O benchmark sintético de 12×12×8 m, tokens de 0,5×0,5×1 m e muralha, comparou:

| Resolução | Nós expandidos | Custo da rota (m) | Tempos locais observados |
|---|---:|---:|---:|
| 0,5 m | 136 | 12,192388 | aproximadamente 3–8 ms |
| 1 m | 44 | 12,899495 | aproximadamente 1,2 ms |

O rascunho usa 0,5 m pela rota menos grosseira nesse caso; o mestre pode escolher outra resolução. Medida de fixture pequena, sem promessa de latência de produção. Orçamento padrão do rascunho: 100.000 nós; faixa técnica validada 100–250.000. Atingir o limite recusa a busca sem gastar recursos. Cache concorrente limitado a 64 consultas usa cena percebida, perfil, modo, orçamento, condições e destino/ataque; mudanças relevantes alteram a chave. Regiões acima de 20.000 posições não são retidas no cache.

## Percepção, autoridade e consentimento

`MapDefinition` é imutável por ID/revisão; `MapInstance` fixa a definição para um encontro e recebe alterações dinâmicas auditadas. `SpatialEntity` contém volume, bloqueios, terreno, cobertura, integridade/estado, metadados, visibilidade e gatilho tipado opcional. Criar/remover/quebrar muralha altera a cena consultada imediatamente. Revisões anteriores e lore não são reescritas.

`PerceptionService` combina autorização da ficha com conhecimento espacial explícito ou visão aprovada. Ficha pública não torna posição pública automaticamente. `publicPosition`, conhecimento por controlador e alcance de visão são decisões explícitas; sem política aprovada não se inventa visão. Fonte, metadados reservados, volumes ocultos, gatilhos não conhecidos e perfis de outros controladores não vão ao jogador. Rotas e regiões alcançáveis usam somente essa cena percebida. Equipes internas são anonimizadas mantendo a relação operacional, sem incluir nomes secretos em fingerprints.

`ArenaProjection` e a projeção do combate filtram posições pelo mesmo conhecimento. A revisão do jogador só muda quando sua visão autorizada muda; a revisão global de geometria não é enviada. Duas pessoas que controlam o mesmo ator e percebem a mesma cena recebem o mesmo plano. Busca, exportação e SignalR preservam os filtros existentes.

Prévia não grava, rola ou cobra. A confirmação informa apenas o fingerprint do plano e a revisão; o servidor reconstrói o plano percebido e recusa divergência. Durante execução, a cena autoritativa completa valida cada segmento. Obstáculo desconhecido pode interromper o movimento com descrição genérica, sem expor ID, contorno, fonte ou rota alternativa. O movimento executado e efeitos anteriores permanecem registrados.

Revisões incluem recursos/equipamentos e custos conhecidos do controlador, sem publicar campos privados. Ataques novos guardam o custo aprovado na declaração: se ele mudar enquanto aguardam reação, a resposta é recusada antes de RNG/cobrança, e o mestre precisa cancelar a resolução para nova aprovação. As políticas continuam imutáveis por revisão e fixadas durante o encontro; o teste usa alteração permitida do controle. Planos legados sem esse campo opcional preservam compatibilidade, sem inferir aprovação histórica inexistente.

Oportunidades pausam na fronteira real de alcance, consumindo apenas o movimento até esse ponto. A reação usa o motor da fase 05 e a capacidade por rodada vigente. A trajetória persiste no snapshot. Depois da reação/efeito, o controlador revisa uma continuação a partir da posição/vida/condições/alvo atuais e confirma novamente. Essa pausa explícita evita assumir consentimento para rota diferente. Imobilização/morte cancela o restante; alvo deslocado não recebe ataque fora do alcance nem perde ação principal inválida. A opção de cancelar conserva o que já foi executado.

Gatilhos de cena são dados tipados aprovados: condição e/ou impacto com parcelas. Usam o mesmo pipeline de mitigação e ledger, inclusive restrições solares, sem executar scripts ou definir técnicas canônicas. Efeito conhecido aparece no risco da prévia; efeito reservado é resolvido apenas na execução. Capacidade genérica de teleporte exige alcance, custo de movimento e custo de ação explicitamente aprovados, além das políticas energéticas pertinentes. Valida destino e não abre oportunidade; áreas no destino ainda podem agir. Teleporte não entra no grafo A*. Intangibilidade ignora apenas IDs de obstáculos autorizados para passagem, sem apagar bloqueio de efeito automaticamente.

### Correção após QA: caminho zero e oportunidade por ataque

A execução verifica a conclusão do caminho antes da restrição de deslocamento. Um ataque mental aprovado, já em alcance, pode resolver com movimento zero sob Agarrado ou Paralisado. Vida, requisitos corporais/fala, custo, alvo e geometria continuam no validador de ataque; deslocamento efetivo continua sujeito às restrições.

A janela `arena-movement` persiste `EligibleAttackIds`: somente ataques cujo próprio alcance foi cruzado naquele ponto, agrupados pela tolerância espacial aprovada. Alcance atual, sozinho, não autoriza trocar a adaga que disparou a janela por uma lança. A resposta exige pertencer à lista e revalida os requisitos atuais. A projeção filtra a lista pelo conhecimento do controlador e pela validade atual; a interface oferece apenas essas opções. Os IDs sobrevivem ao snapshot/reconexão. Janelas antigas da arena sem essa evidência permitem declinar e revisar a continuação, sem inferir golpes elegíveis; janelas legadas sem arena conservam o fluxo anterior. Campo opcional no JSON, sem migração adicional.

## Integração e apresentação

### Correção após QA: ocupação da parcial e corpos arrastados

`ArenaProjection.NavigationKnowledge` delimita quais perfis fornecem capacidades à prévia: somente os controlados pelo solicitante, ou todos para o mestre. Corpos/posições arrastados são os percebidos; intangibilidade reservada de outro perfil não altera rota/cache/fingerprint do controlador. `knownProfiles` é contexto calculado no servidor, nunca autoridade enviada pelo cliente. A execução usa todos os perfis na cena completa.

Quando o alvo do ataque pertence ao grupo arrastado, o objetivo calcula alcance e raio até a posição traduzida desse alvo, usando heurística zero para preservar admissibilidade. Mover ambos não reduz a distância relativa. Ataque já em alcance continua com caminho zero; não são anunciadas oportunidades entre membros pela translação conjunta.

`SpatialMovement` reúne a verificação de segmentos e destinos de quem puxa e dos participantes diretamente agarrados por ele. As posições relativas se conservam, como na execução existente. Cada corpo usa suas dimensões, bloqueios/intangibilidade aprovados e relação de equipe para o trânsito; a ocupação final não permite sobreposição com aliados. Os corpos que se deslocam juntos não são tratados como obstáculos imóveis nas posições anteriores, nem cruzam o alcance uns dos outros por essa translação conjunta.

A* valida ambos os corpos por aresta e no objetivo; Dijkstra filtra as mesmas paradas. A rota parcial seleciona o último nó legal do prefixo dentro do orçamento e conserva o custo acumulado até ele, podendo resultar em origem/custo zero. Não toma outra rota sem aprovação. A composição e os deslocamentos relativos entram na chave de cache e no fingerprint. A prévia deriva os corpos apenas da cena percebida e não incorpora posições, identidades ou metadados ocultos.

Na execução, os segmentos são novamente validados na cena completa. Destino, pausa de reação/efeito e registro da última parada legal consideram o grupo inteiro. Se uma interrupção ocorreria durante trânsito sobre aliado, a posição de todos e o movimento gasto voltam ao último prefixo com parada legal; dano/eventos já resolvidos não são apagados. Mantidos custo duplo, permissões, consentimento e regras anteriores; sem migração ou cânone novo.

`CampaignAction.Arena=21` reutiliza autorização, CSRF, recibo, revisão, auditoria e outbox atômicos. Autorização precede replay. Erros não alteram RNG/recursos. Com arena vinculada, comandos diretos de movimento/ataque do combate são recusados também no motor headless: jogador, mestre e controlador automatizado passam pelo planejador. HP/energia e integridade continuam nas fontes existentes; a correção do escudo e o limiar genérico da fase 05 foram preservados.

Migração 007 só acrescenta `Arena:null` aos snapshots antigos. Não cria mapa, dimensão, capacidade ou token automaticamente. `arena-1` identifica eventos da aplicação. UI em React/SVG nativo, com pan/zoom, seleção/inputs por teclado, régua, altitude, volumes/terreno, barras autorizadas, caminho, região alcançável e confirmação. Esta escolha evita introduzir um renderer externo sem necessidade nesta entrega; Phaser/Pixi continuam opções futuras mediante decisão e validação. A renderização apresenta projeções e não governa regras.

P01/P03/P06/P09/P14/P15/P16/P18/P23/P24 continuam explícitas. Não há catálogo novo de poderes, IA, gerador, estatísticas da fase 11 ou publicação. A fase 07 não está autorizada.
