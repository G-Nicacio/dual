## L11-QA — edição vigente, histórico e executor

O lote talentCatalog seleciona explicitamente uma revisão por ID. Revisões verificadas anteriores são arquivadas no mesmo agregado, sem alterar aquisições antigas. Nunca escolher versão por ordenação. Reintrodução alterada é recusada; legado com memória já perdida recusa revisão desconhecida até recuperação comprovada.

Public/Verified publicam descrição, sem autorizar executor novo. Comandos GM23/24 autorizam/revogam operacionalmente um talentPin {id,version} com motivo; o servidor valida a revisão e cria o vínculo ao fingerprint/ator. Não são evidência canônica dos oito gates. Aprovações não transitam entre revisões e não habilitam geração. O editor apresenta os gates sem JSON bruto. [Contrato](decisions/0030-l11-qa-talentos-historico-gates.md).

## L11 — dry-run reservado do lote

POST /api/campaigns/{id}/catalog-dry-run recebe o mesmo CampaignCommand de Assets/ImportCatalog, com commandId, expectedRevision e assetChange.catalog. Apenas mestre autenticado; não é endpoint de publicação. Retorna canImport/error/records/consequences e revisão corrente, inclusive duplicatas, conflito de revisão, fontes, visibilidade, campos obrigatórios e referências inválidas. Os erros de ciclo e visibilidade vêm do mesmo importador. Payload desconhecido continua recusado pelo contrato JSON da API; não há campos para enviar evidência autoral ou de executor.

A interface mostra o diagnóstico antes da confirmação. Idênticos são normalizados pelo importador existente (integridade padrão de item não cria conflito artificial). A confirmação continua em /commands e revalida lote, revisão e autoridade; relatório anterior não concede permissão. Gates desconhecidos não viram aprovação por Verified. A compatibilidade de Vox exige evidência individual adicional; outros executores não são afirmados a partir de narrativa. Inventário privado não é DTO importável.

## L10 — evidência reservada de arbitragem e R004

AssetChange aceita arbitration opcional com source, revision, consequence, lifecycle, reversal não vazios. Somente mestre, nas operações documentadas no ADR0028. Campo desconhecido ou operação incompatível não vira executor. Autoridade autenticada, comando, entidade e instante ficam na auditoria/histórico; evidência só na projeção privada. Consequência usa a visibilidade existente do recurso. Reversal/lifecycle são registro, não código nem agenda automática; use expiração/restauração legítimas.

EnergyPolicy origin=1 identifica ambiente: aprovação explícita, custo com Controle100% e sem sobretaxa própria; sem saldo ambiental paralelo, Eco puro ou mutação de saldo pessoal. AmbientPosition continua reservado e validado contra Klatka; posição ausente não prova fonte interna. Source/Version/Id e trace da ativação conservam proveniência. Disponibilidade é aprovada por fonte/política, não inferida de lore.

## L09-QA-HF1 — precedência em 20/12/2026

As quatro decisões complementares do diretor, em **20/12/2026**, são: (1) Bastion convencional → Fortaleza persistente → mitigações pessoais; (2) absorção proporcional por componente elegível em cada camada; (3) Klatka resolve o corpo completo dentro ou fora, com arbitragem persistente quando não houver posição válida; (4) queda sem Derrubado automático, com eventual Atletismo arbitrado pelo mestre, sem altura mínima ou CD universal inventadas. A decisão anterior de iniciativa permanece vigente e foi integrada às janelas antigas de ataque, manobra e Strahl, com revalidação entre participantes.

[Relatório atual](l09-qa-hf1-relatorio.md) · [ADR0026](decisions/0026-l09-qa-hf1.md). Candidato homologado, aguardando auditoria e aceite do diretor, sem stage/commit/push/deploy/L10/L11. Registros anteriores incompatíveis são históricos. Cronos/Thalya seguem discussão autoral, sem cadastro do pacto antigo.

O impacto direto tipado preserva Direct, Type, Blockable e BypassesBarriers na absorção. BypassesBarriers=false é omitido no JSON; somente um contrato confiável aprovado pode estabelecer bypass. Cada camada preserva frações decimais e corrige apenas resíduo de representação, sem rateio inteiro na absorção. O floor/rateio final do motor continua posterior às mitigações. Uma mitigação pessoal fixa global de um dano composto ainda precisa distribuição própria; Bastion não cria essa regra.

O estado persistido inclui PendingResolution.Priority (reator principal, ordem, índice e escolha), Bastion/PrimaryRacial comprometidos e PriorityCompleted; ausência/default não altera fingerprints legados. Formation guarda origem corporal, resultados e decisão de contato posterior. As extensões são opcionais em JSONB, sem migração SQL. Projeção individual de formação mostra arbitration/suggestedDestination; controlador não fornece lista de vítimas nem faces. Fortaleza mostra remainingCapacity somente a quem controla o portador ou ao mestre.

ManifestationCombatRules.PrepareResolvedImpact recebe DamageResolution já resolvida e não absorve novamente. ManifestationEffects genérico/HealthCommand manual não possuem tipo/direto/bypass suficientes; continuam arbitragem de consequência, sem presumir escudo. Efeitos tipados de ataques de equipamento, Relíquia/inata e Vox usam o executor correspondente quando o contrato já existe. Categoria/lore não habilitam um executor novo.

## L09-QA FINAL — contrato atual (20/12/2026)

RacialCapabilityRequest aceita bonusActivation para Doskonałość Expert/Mestre ou fortress para Bastion Mestre. Modalidades exclusivas revalidadas pelo servidor. Cisza nova usa remainingOwnTurns/skipActivationTurn; approvedDurationSeconds é legado, não governa novas ativações. Klatka exige cubo interno6×6×6 e usa cadência global fixada pelo servidor, ignorando escolhas legadas. approvedHartowanieReduction não governa mais a contribuição de Doskonałość, que é+10p.p. universal.

SpatialEntity.rupture é arbitragem GM tipada: id/referenceCost/difficulty/maximumIntegrity/source/reason/consumed, para entidade dinâmica mundane com integridade autoritativa. Não é parâmetro de comando do controlador. ItemId opcional vincula o item mundano real: backend captura itemFingerprint/ownerPosition, revalida integridade/posição e usa WearItem com overlays; materialização energética é recusada. Sem itemId, afeta apenas a entidade da arena. Arena remove o objeto reservado da projeção não-GM; o seletor recebe apenas ID/nome conhecidos. Uma tentativa consome a aprovação; nova tentativa exige nova arbitragem.

ManifestationDefinition.amplifiableParameters contém id/kind/baseValue/source; kind tipado Damage0,Range1,Duration2,TargetCount3,EntityCount4,Attribute5. Revisão/fonte e técnica de origem obrigatórias; não permite Vox, qualitativos ou efeito absoluto. O helper calcula só parâmetro escolhido; não cria executor conceitual. Campos opcionais novos omitidos quando vazios preservam hashes legados. [Relatório e limitações](l09-qa-final-relatorio.md).

## Registro anterior preservado (histórico)

# Formato dos catálogos da fase 04

## Extensões L09 — arsenal racial

`ManifestationTargeting.racial` discrimina Instinct0, Flight1, Doskonalosc2, Blutspur3, Cisza4, Przeskok5, Kotwica6, Zbrojownia7, Bastion8, Klatka9, Hollenschrei10, Odbicie11 e Rozbicie12. Continua exigindo origem Character, revisão verificada, conhecida/elegível e pin no perfil/encontro. Efeitos genéricos, custos textuais não representados, cooldown/usos não adaptados ou modos conflitantes não habilitam execução.

`CombatProfile.racialCapabilities` é lista de DefinitionPin; `NavigationProfile.racialFlight` é um pin de Voo, com `requiredRegions` na revisão e anatomia funcional. Instinto/Voo/Zbrojownia não têm masteryId; os demais usam maestria individual. As ações são fixadas por capacidade. O comando é UseRacialCapability38; a escolha persistente de concentração é ResolveRacialInterruption39. Manter o resultado da própria decisão não usa a capacidade e continua permitido após sua perda; rerrolar exige acesso/conhecimento vigente. O pin técnico da resposta de recusa não concede manifestação. Reutilizar prévia/confirmar de combate, sem fornecer custo, HP ou resultado no request. Dado físico fica reservado ao mestre.

Contrato opcional da revisão: `approvedDurationSeconds`+`durationSource` para duração explicitamente arbitrada; `barrier` com Body/Thickness/Source e flags de geometria para fixture aprovada; `approvedMaintenanceBoundary` NextGlobalBoundary0 ou FollowingGlobalBoundary1 com `maintenanceSource` para Klatka; `ammunitionReferenceCost` para munição; `acceptanceSelectionName` para mapeamento explícito a escolha válida da Aceitação; `approvedHartowanieReduction`0–1+`amplificationSource` para redução absoluta já arbitrada, sem alterar limiar5%. Nenhum desses campos aprova cânone automaticamente. FirstMaintenanceAt do request não é um controle da cadência e é recusado.

`EnergyPolicy.ambientPosition` é posição comprovada da fonte ambiental, reservada ao mestre; em recinto de isolamento, fonte não comprovada/externa é recusada. `ResourceState.arsenal` e isolamento ambiental são estados produzidos pelo motor, não aceitos como configuração genérica. Materializações mantêm prova do criador e cópias separadas; não fabricar ItemModel sem dados legítimos. O registro de sangue usa AssetAction.RecordBloodSample41 e CommandId vazio no request; o servidor grava o comando real, e apenas o mestre pode registrar. A UI fica em Técnicas e Relíquias; o controlador usa somente o rótulo autorizado da amostra.

Definições podem marcar `duration.requiresConcentration` explicitamente; Höllenschrei não infere concentração por categoria/nome. Um projétil convencional só é refletível quando `CombatAttack.reflectable` está explicitamente aprovado, além do Strahl convencional suportado. Origem/natureza e refletor ficam separados no histórico; não expor esse estado bruto em projeção de jogador. [Inventário, limites e parâmetros](l09-inventario.md).

## Regras executáveis do modelo de equipamento

`mechanics` é um bloco opcional do item. Sem ele, o modelo mantém exatamente as contas anteriores, e nenhum valor é deduzido pelo nome ou pela família. Campos:

- `baseStrength`: FOR pedida. Abaixo dela, a arma perde 3 de acerto e 2 m; o escudo, 3 de Bloqueio e 2 m; a armadura, 3 de CA passiva e metade do movimento.
- `movementPenalty`: metros descontados enquanto a peça está equipada.
- `forms`: formas do dano físico, 0 cortante, 1 perfurante, 2 contundente e 3 projétil. A primeira é a padrão; o ataque pode escolher outra da lista com `form`.
- `twoHandedDice`: dados da empunhadura de duas mãos, pedida no ataque com `twoHanded`. Recusada com escudo equipado.
- `accuracy`: lista de `condition`, `value` e, só em 2, `metres`. Condições: 0 sempre, 1 adjacente, 2 além da distância, 3 metade final do alcance, 4 oportunidade, 5 contra Aparo, 6 em duas mãos.
- `armorPenetration`: fração da redução convencional ignorada. `parryBonus`: bônus no Aparo feito com a arma. `extraDefensiveWear`: fração a mais de desgaste imposto à defesa.
- `reductions`: linhas de `fraction` por `form` na armadura; a linha sem forma vale para o que não tem linha própria. `projectileBlockBonus`: Bloqueio extra do escudo contra projétil.

- `ammunitionType`: texto livre que casa a arma com a munição; as duas precisam declarar o mesmo. `magazine` é quantas cargas a arma guarda e `reloadCost` é 0 ação principal ou 1 ação bônus. Com carregador, o ataque gasta carga da própria arma e a recarga a completa a partir da pilha.

Com o bloco presente, a faixa de armadura e o bônus de escudo do modelo somam aos bônus digitados no perfil do participante, que passam a significar valor adicional.

## Costas viradas

Não existe direção no mapa. Quando o alvo está de costas, o mestre adiciona a ele a condição `back-turned`; com `sourceCharacter`, vale só para aquela pessoa. Lâminas curtas de Expert e Mestre leem essa marca. O crítico garantido fora de combate continua sendo arbitrado.

## Vox por ação bônus e por acontecimento declarado

`activation.actionCost` igual a `bonus` gasta a ação bônus do turno. Uma reação (`actionCost` igual a `reaction`) com `trigger` igual a `declared-event` é usada fora de uma janela de ataque: o mestre declara o acontecimento que a provocou, e a reação da rodada é gasta normalmente. Os outros gatilhos continuam exigindo a janela correspondente.

## Extensões L08-QA FINAL

Liberação mantém instância genérica e origem Relic; Imposição mantém o valor serializado Expansion e origem da técnica própria. Controlador só executa diretamente o recorte self conhecido sem efeitos/manutenção e com custos conhecidos; o servidor resolve contexto e revalida todas as referências. Prévia de Imposição não sorteia ou expõe tentativa futura.

`Relic.releaseConstraint` opcional, restrito ao mestre, possui `groupId` e `source`; mesma identidade de grupo impede Liberações simultâneas. Não associar nomes, nem inventar IDs canônicos. Uma raiz de Liberação agendada pode fixar `maintenanceGroup` interno de políticas Relic próprias na mesma cadência explícita. O cliente não registra esse grupo como efeito temporal genérico; ele deriva das políticas verificadas da revisão. Pagamento simultâneo, integral e fixado; campos nulos omitidos mantêm compatibilidade JSON. Cadências independentes e raízes temporizadas com efeitos estruturados continuam sem adaptador. [Contrato e limites L08](l08-qa-relatorio.md).

Importação exclusiva do mestre, com prévia e confirmação. Estes exemplos são **fixtures sintéticas de engenharia, sem valor canônico**; não são carregados automaticamente. Referência exata dos campos/enums: `src/Dualidade.Domain/Assets.cs`. Campos desconhecidos e scripts são recusados; toda revisão tem ID, versão e fonte. Visibilidade: 0 mestre, 1 controlador autorizado, 2 campanha. Não inclua segredo no texto de uma definição compartilhada.

Um lote mínimo para exercitar uma arma e propriedades:

```json
{
  "items": [{
    "id": "fixture-weapon", "version": "teste-1", "name": "Arma sintética",
    "kind": 0, "source": "Fixture de engenharia, não cânone", "verified": true,
    "visibility": 1, "weightKg": null, "price": null, "rarity": 0,
    "weapon": { "family": "long-blades", "dice": [{ "count": 1, "sides": 6 }],
      "allowedAttributes": [0], "reachMetres": 2, "hands": 1,
      "requirements": "Fixture", "effects": "Sem efeito automático" }
  }],
  "manifestations": [],
  "properties": [{
    "key": "strength", "version": "teste-1", "name": "FOR",
    "type": 0, "unit": "pontos", "appliesTo": [0], "onErase": 0,
    "source": "Fixture de referência de campo", "visibility": 1
  }, {
    "key": "dimensionality", "version": "teste-1", "name": "Dimensionalidade",
    "type": 0, "unit": "dimensões", "appliesTo": [5], "onErase": 1,
    "minimum": 1, "defaultValue": { "number": 3 },
    "source": "Contrato de teste P003", "visibility": 0
  }]
}
```

Criar duas cópias da arma no painel não duplica seu modelo. Desgastar uma até zero mantém a outra. Integridade omitida usa a tabela de raridade 100/200/400/800/1600; valor específico pode ser informado na revisão. Raridade de arma adiciona +0..4 ao acerto sem alterar dados. Tipos de item: 0 arma, 1 escudo, 2 armadura, 3 consumível, 4 munição, 5 ferramenta, 6 acessório. Peso/preço `null` significam desconhecidos, nunca zero inventado.

Quantidade de equipamento é sempre1 por cópia. Apenas tipos3/4 (consumível/munição) empilham. Pilha antiga de equipamento exige separação explícita pelo mestre; não importe quantidade2 como duas armas com integridade compartilhada. A integridade escrita vigente governa ações/carga até a restauração; o estado de destruição não pode ser desfeito por nova escrita. Ver [ADR0006](decisions/0006-inventory-integrity-fix.md).

Para FOR, registre entidade Personagem e fonte “FOR existente”, sem valor independente. Para dimensionalidade, registre primeiro uma entidade Cenário e use fonte independente com `{"number":4}`. Apagar produz 3, escrever `{"number":2}` é válido. Tipos: 0 número, 1 texto, 2 booleano; valores têm exatamente um dos campos `number`, `text`, `boolean`. Domínios e aplicabilidade são validados. `onErase`: 0 indisponível, 1 correção padrão, 2 consequência manual. Não registre ID, permissão, dono ou estado “vivo” como propriedade manipulável.

Manifestação manual mínima, para importar em outro lote:

```json
{
  "manifestations": [{
    "id": "fixture-manual", "version": "teste-1", "name": "Manifestação sintética",
    "publicDescription": "Exercício manual de engenharia",
    "mechanics": "Uma consequência explicitamente arbitrada",
    "category": 8, "origin": { "entityKind": 0 },
    "access": { "requirements": [], "eligible": true, "known": true },
    "activation": { "kind": 0, "actionCost": "manual" },
    "targeting": { "resolution": 0 },
    "duration": { "unit": "manual", "survivesAccessLoss": false },
    "effects": [{ "order": 0, "operation": 0, "onResult": "manual",
      "description": "Consequência narrativa confirmada pelo mestre" }],
    "source": "Fixture sintética, não poder canônico",
    "verified": true, "manualOnly": true, "visibility": 1
  }]
}
```

Categorias: 0 Vox, 1 Vox0, 2 racial, 3 Arte Demoníaca, 4 inata, 5 Relíquia, 6 Imposição, 7 Liberação, 8 especial. A categoria 6 conserva o discriminador numérico e o símbolo legado C# `ManifestationCategory.Expansion` para compatibilidade; não é uma segunda categoria. Inata/Imposição referenciam `origin.techniqueId` existente; Relíquia/Liberação referenciam `origin.relicId` existente, vínculo e consentimento. Maestria, requisitos, conhecimento e elegibilidade são dados distintos; o mestre arbitra o que ainda não tem execução automática.

Efeitos: 0 manual, 1 dano, 2 cura, 3 energia, 4 condição, 5 anatomia, 6 propriedade, 7 movimento, 8 entidade, 9 acesso, 10 integridade. Dano/cura exigem `amount>0`; energia aceita ajuste explícito limitado à reserva; integridade positiva desgasta, negativa repara cópia não destruída. Propriedade usa `referenceId`, `propertyAction` (0 apagar, 1 escrever, 2 ambos) e `propertyValue` tipado. Cura escolhe parcelas e usa o método/restrições da revisão. Condição de combate/movimento/entidade/acesso permanecem reconhecimento manual, sem fingir que foram executados.

`onResult` aceita `always`, `manual`, `success`, `failure`, `critical`. O resultado é declarado pelo mestre no registro manual; só suas etapas aplicáveis são confirmadas, em ordem. Crítico também habilita etapas de sucesso, sem multiplicador de dano implícito. Nenhuma rolagem ou resolução de defesa foi antecipada. Custos pagos vêm de `energyPolicyIds` registradas na ficha, nunca de um total enviado pelo cliente; `maintenancePolicyIds` e unidades de turno/evento são contratos para integração posterior.

Para herdar, use `inheritsId`, `inheritsVersion`, `explicitOverrides`. Grupos possíveis: `origin`, `access`, `activation`, `targeting`, `duration`, `effects`, `energyPolicyIds`, `maintenancePolicyIds`, `maximumUses`, `cooldownSeconds`, `resourceCosts`, `presentation`. Grupo não marcado herda o pai. Ciclos e tornar pública uma definição herdada de pai reservado são recusados. Encerrar a janela de revisões e abrir outra é necessário para os próximos usos receberem a nova versão; instâncias antigas permanecem fixadas.

Talentos também usam catalog-dry-run, com CampaignAction.ImportTalents e talentCatalog. SheetCatalog.PrepareImport é compartilhado pela prévia e confirmação; o editor exige confirmação com a revisão avaliada. O lote continua substituindo a edição atual, mostra remoções e protege aquisições fixadas. O contrato existente não permite duas revisões simultâneas do mesmo ID de talento; uma troca incompatível com aquisição legítima é recusada. A coexistência v1/v2 com instâncias antigas é demonstrada para manifestações, sem atribuir essa capacidade ao catálogo de talentos. Essa limitação técnica não é pendência autoral nem foi contornada por identidade inventada.

### Perks de equipamento

O lote de equipamentos aceita uma lista `perks`. Cada perk tem identificador, versão, nome, raridade (3 épico, 4 lendário), família, textos de compatibilidade, gatilho, efeito e limite, fonte e `fit`, que diz em que peça ele cabe:

- `kinds`: arma (0), escudo (1), armadura (2) ou acessório (6). Ferramenta, consumível e munição não recebem perk.
- `families`, `forms`, `hands` e `categories` restringem a família de maestria, as formas de dano, as mãos da arma e a categoria da defesa.
- `models` lista modelos específicos. `requires` descreve uma função que nenhuma ficha declara sozinha, como um sensor. Com `requires` e sem `models`, o perk existe na biblioteca e nenhuma peça o recebe ainda.
- `blocked` guarda o motivo de um perk que não pode ir para peça alguma.

O modelo aponta para um perk em `perk` (`id` e `version`), da mesma raridade dele. A importação recusa perk incompatível (`perk_incompatible`) ou inexistente (`catalog_reference_missing`). A escolha é do modelo: toda cópia tem o mesmo perk.

`rule` liga o perk a um gatilho que o sistema resolve: `effect` (número do `PerkEffect`), `value` e, quando o gatilho pede, `secondary`. Os números ficam aqui, então recalibrar um perk é publicar outra revisão. Sem `rule`, a peça mostra o texto e o mestre aplica: o sistema nunca finge que aplicou.

Regras comuns: só vale peça vestida ou na mão, inteira, com a pessoa certa; duas peças com o mesmo perk contam uma vez; "1 por rodada" é a rodada global, mesmo com turno extra; bônus de dano de perks entram separados da raridade; reduções entram depois das defesas e multiplicam o que sobrou.

O flanco é uma condição que o mestre marca no alvo, com `definitionId` igual a `flanked`. Sem origem vale para todos; com origem, só para aquela pessoa.

### Arma em movimento e manobra favorecida

- Em `mechanics.accuracy`, a condição 7 vale depois de gastar metade do deslocamento no próprio turno, e a 8 só no primeiro ataque desse turno. A metade usa o deslocamento de um movimento normal, já com carga, condição e armadura. Reação e contra-ataque não contam.
- A condição 9 soma quando o tiro se beneficia de Mirar. Só vale em arcos, bestas e armas de fogo.
- `mechanics.maneuver` traz `kinds` (0 agarrar, 1 derrubar, 2 empurrar, 3 puxar, 4 desarmar) e `value`. Com a arma na mão, a manobra soma `value` no teste e pode ser tentada até o alcance da arma. Duas armas que ajudam na mesma manobra não somam. `value` zero só estende o alcance.

### Arma de vestir

Luva, manopla, garra e greva são arma (`kind` 0) sem `weapon`, com `mechanics.unarmed`: `accuracy`, `dice`, `forms` e `returnReduction`, todos opcionais. `returnReduction` é a parte do dano de retorno que a peça evita ao golpear superfície resistente (0,25 para 25%): aparece no item e o mestre aplica, porque nenhum executor calcula esse retorno. No perfil de combate, o golpe desarmado de Artes Marciais aponta para a peça em `gearId`, uma por golpe. O ataque soma o dado, o acerto, a raridade e, sem `form` escolhida, usa a primeira forma da peça. Os números são lidos na hora do golpe: peça quebrada ou guardada deixa de ajudar, e o golpe segue sem ela. O desgaste vai para a peça.

### Bônus de atributo por raridade

O modelo raro, épico ou lendário pode trazer `attribute`: `kind` (0 Força, 1 Velocidade, 2 Constituição, 3 Precisão, 4 Inteligência, 5 Vontade), `place` e `limit`. A raridade dá a parte e o teto de cada peça: 5% até 25, 10% até 75 e 15% até 150, sempre sobre a base. As peças somam entre si, sem teto global.

- Vale só enquanto a peça está em uso e inteira: arma e escudo na mão, armadura e acessório vestidos. Mochila, cinto e chão não contam.
- Duas mãos seguram duas peças de uma mão ou uma de duas. Só uma armadura conta: em combate, a do perfil. Acessórios e armas de vestir (sem `weapon`) com o mesmo `place` disputam as `limit` vagas, e a ordem do inventário decide, nunca a raridade. Braço ou perna perdidos reduzem as vagas do que se usava neles.
- A posição escrita na peça é que vale: `mão`, `mãos` ou `equipado` para arma e escudo; `equipado` ou `vestido` para armadura, roupa e luva. Qualquer outra posição não conta.
- A base não muda, então a peça não ajuda a cumprir o próprio requisito.
- Constituição muda o HP máximo. O HP atual acompanha pela reconciliação comum, uma única vez por comando e sem curar por tirar e recolocar a peça. Durante a Trwanie o HP fica congelado e o máximo muda na hora. No encerramento o teto vem antes da dívida: se o máximo ficou abaixo do HP congelado, ele sobe até o HP, e só então o dano da fila entra, uma vez. Recuperar a peça depois devolve o máximo sem curar.

### Cibernética

Sistemas, implantes e operações têm catálogo próprio. Veja [cibernetica/regras.md](cibernetica/regras.md).


## Talentos de atirador

O efeito tipado (`effects[].kind`) liga o talento à regra. Os números ficam na definição e o mestre autoriza o executor, como nos outros talentos com efeito automático.

| kind | Efeito | value |
|---|---|---|
| 25 | Mirar, com ação bônus: soma no próximo ataque à distância do turno | bônus |
| 26 | O tiro mirado ignora cobertura parcial | vazio |
| 27 | O tiro mirado amplia a margem de crítico | pontos |
| 28 | Mirar gastando o movimento que resta, com ao menos metade dele | vazio |
| 29 | O tiro mirado ignora também a cobertura elevada | vazio |
| 30 | Mirar sem custo depois de percorrer metade do deslocamento. Exige `maxUses` e recarga por descanso | vazio |
| 31 | Primeiro ataque à distância depois de percorrer metade do deslocamento | bônus |

Mover-se depois de mirar cancela o benefício. O ataque gasta a mira, acertando ou não. Reação e contra-ataque não usam nenhum dos dois.

## Outros talentos de combate

Valem para o ataque convencional, inclusive com Relíquia ou arma divina. Vox, Strahl e as outras manifestações não recebem nada daqui. Duas fontes do mesmo efeito não somam: vale a maior.

| kind | Efeito | value |
|---|---|---|
| 32 | Com uma única arma corpo a corpo, amplia a margem de crítico contra quem não tem reação | pontos |
| 33 | Errar ajuda o próximo ataque contra o mesmo alvo, até o fim do próximo turno | bônus |
| 34 | O efeito 33 dura até acertar ou atacar outro alvo | vazio |
| 35 | Acertar com o efeito 33 soma dados da arma | dados |
| 36 | Acertar quem reagiu ajuda o próximo ataque contra ele | bônus |
| 37 | Acertar quem não tem reação atrapalha o próximo ataque dele contra você | pontos |
| 38 | Crítico contra quem não tem reação soma dados antes do multiplicador | dados |
| 39 e 40 | Contra-ataque vindo de Aparo: dados e margem de crítico | dados, pontos |
| 41 | Esquivar ajuda o próximo ataque contra o agressor, até o fim do próximo turno | bônus |
| 42 | Esquivar soma à CA passiva até o começo do próximo turno | bônus |
| 43 | Bloqueio que segura o golpe reduz também o dano que restou | fração |
| 44 e 45 | Desarmado: trocar de atributo entre turnos seguidos ajuda o acerto; se o anterior acertou, soma dados | bônus, dados |
| 46 | Desarmado contra alvo caído | bônus |
| 47 | Corpo a corpo contra alvo com a condição `flanked` | bônus |
| 48 | Primeiro corpo a corpo depois de se aproximar do alvo metade do deslocamento | dados |
| 49 | Acertar à distância atrapalha o próximo ataque do alvo contra um aliado seu, até o seu turno | pontos |
| 50 | Parte do deslocamento máximo gasta para se levantar | fração |
| 51 | Ignora terreno difícil que o mestre classificou como convencional | vazio |
| 52, 53 e 54 | Dash, Desengajar e Postura como ação bônus. Com `maxUses`, exige recarga por descanso | vazio |
| 55 e 56 | Golpe Pesado, só com arma nas duas mãos: penalidade no acerto e dano | pontos, fração |
| 57 | Penalidade do Golpe Pesado sem ter se movido no turno | pontos |
| 58 e 59 | Compromisso total: penalidade no acerto e dano | pontos, fração |
| 60 | Golpe Pesado multiplica o desgaste do equipamento defensivo | fator |
| 61 | Golpe Pesado contra alvo caído | dados |
| 62 | Golpe Pesado atravessa parte do que o Bloqueio seguraria | fração |
| 63 | Golpe Pesado que também ganhou o efeito 48 | bônus |

Dado adicional é mais um dado do mesmo tamanho da arma. O jogador declara o Golpe Pesado antes da rolagem.

## Ataques adicionais

Depois de um ataque comum no próprio turno, o jogador pode declarar um ataque adicional que o talento oferece. É um só por ataque comum, gasta a ação bônus (menos o 83) e não aceita perk declarado junto. O servidor diz quais estão disponíveis e com quais armas.

O ataque adicional é gasto quando é pago, e não quando se sabe o desfecho. Acertou, errou ou foi evitado por um salto do alvo: a oportunidade e o alvo já contam como usados. Recusado ou cancelado antes de pagar, nada se perde. Um ataque evitado não é acerto nem erro, então não abre a nova tentativa do 84 nem dá os bônus 78 e 80. O ataque comum evitado também toma o lugar do anterior.

| kind | Efeito | value |
|---|---|---|
| 77 | Ataque com a segunda arma, sendo as duas de uma mão: parte do dano | fração, até 1 |
| 78, 79 e 80 | Acerto do segundo ataque: o primeiro acertou o mesmo alvo, o alvo é outro, ou o primeiro errou o mesmo alvo | bônus |
| 81 | Tipos de dano diferentes e os dois acertos no mesmo alvo | dados |
| 82 | Os dois acertos no mesmo alvo abrem a guarda dele para o próximo ataque de um aliado, até o próximo turno de quem abriu | bônus |
| 83 | O ataque da segunda arma não gasta a ação bônus | vazio |
| 84 | Novo ataque com a única arma em uso depois de errar | vazio |
| 85 | Novo ataque desarmado depois de acertar com o efeito 44 | fração do dano |
| 86 | Aparo em Postura com duas armas de uma mão | bônus |
| 87 | Finta como ação bônus, valendo só neste turno | vazio |
| 88 | Bônus de acerto da finta, no lugar de +3 | inteiro |
| 89 | A finta pode trocar o bônus por sair sem ataque de oportunidade do alvo | vazio |
| 90 | A finta pode trocar o bônus por atravessar parte do Bloqueio | fração, até 1 |
| 91 | A finta tira do alvo as reações contra o próximo ataque. O uso sai se a finta der certo; a marca sai quando o ataque é pago | vazio, com limite por descanso |
| 92 | Finta livre, uma por turno, contra quem foi atacado no turno anterior | vazio |
| 93 | Desafio: bônus contra o adversário designado, a mesma penalidade contra os outros | inteiro |
| 94 | Agarrar como ação bônus depois de acertar golpe desarmado | vazio |
| 95 | Derrubar como ação bônus depois de acertar golpe desarmado | vazio |
| 96 | Derrubar de graça quem já está agarrado, uma vez por turno, depois de acertar golpe desarmado | vazio |
| 97 | Derrubar como ação bônus depois de acertar Golpe Pesado | vazio |
| 98 | Empurrar depois de acertar Golpe Pesado; o alvo só resiste com Força | metros, até 10 |
| 99 | Agarrar e, em seguida, derrubar sem gastar ação, com um teste para cada. A derrubada exige que o agarrão tenha dado certo e que nada tenha sido feito no meio | vazio, com limite por descanso |
| 100 | Dificuldade a mais para escapar do seu agarrão | inteiro |
| 101 | Quem está caído e agarrado por você não levanta | vazio |
| 102 | Derrubar quem está agarrado causa o dano de um golpe desarmado | vazio |
| 103 | Ao derrubar quem está agarrado, escolher onde ele cai | metros, até 10 |
| 104 | Golpe Pesado atinge um segundo alvo: parte do dano | fração, até 1 |
| 105 | A varredura segue para todos ao alcance | vazio, com limite por descanso |
| 106 | O ataque da segunda arma se divide entre dois alvos: parte do dano em cada | fração, até 1 |
| 107 | Depois de acertar com Impulso, sair sem ataque de oportunidade daquele alvo | vazio |
| 108 | Quem bloqueou não é empurrado pelo Golpe Pesado que bloqueou | vazio |
| 109 | O primeiro Aparo que der certo devolve a reação que gastou, sobrando outra ou não. O limite de reações não muda | vazio, com limite por descanso |
| 110 | Depois de atirar, passo curto sem ataque de oportunidade do alvo, com o movimento que sobrou | metros, até 10 |
| 111 | Reservado, sem execução: o passo entre dois alvos exige declarar o segundo ataque antes de andar. Uma definição com este efeito é recusada | nenhum |
| 112 | Derrubar ou derrotar alguém devolve parte do movimento máximo, uma vez por turno e nunca além do já gasto | fração, até 1 |
| 113 | Bloqueio que segura corta parte do dano restante; quem se defende declara | fração, até 1, com limite por descanso |
| 114 | Acerto de Vox conhecido de alvo único | inteiro |
| 115 | Acerto ou CD de Vox conhecido feito com encantamento | inteiro |

Os efeitos 83, 84 e 85 exigem `maxUses` e recarga por descanso.

O 91 vale só para quem foi enganado: um terceiro com reação própria ainda pode interromper, e continua sendo perguntado. A marca acaba no próximo ataque pago, contra quem for, e só tira as reações se ele for no alvo da finta. Strahl e Vox com teste de acerto também contam como o próximo ataque: gastam a marca. No Strahl comum, na salva e na variante, o alvo enganado não é perguntado; numa mira dividida, os outros alvos respondem normalmente, e a salva inteira conta como um ataque. O Vox com teste de acerto já rola contra a defesa passiva, sem janela para o alvo, então nele só a marca muda. Vox com teste de resistência não é ataque e não gasta.

Quando dois talentos dão o mesmo efeito com limite de uso, o número aplicado é sempre o da fonte que gastou o uso.

## Talentos de Energy

Os números são lidos a cada conta, da definição que o mestre autorizou. A prévia e a cobrança usam a mesma leitura. Duas fontes do mesmo desconto não somam: vale a melhor.

| kind | Efeito | value |
|---|---|---|
| 64 | Desconto no custo de referência de técnica inata e de Relíquia | fração |
| 65 | Desconto no custo de referência dos Vox | fração |
| 66 e 67 | Sobretaxa por uso consecutivo, de qualquer manifestação ou só dos Vox. A comum é 0,25 | fração menor que 0,25 |
| 68 e 69 | Desconto na manutenção, de qualquer manifestação ou só dos Vox | fração |
| 70 | Trocar de manifestação alivia o acúmulo da anterior, uma vez por turno próprio em combate, inclusive o turno extra; ação adicional no mesmo turno não conta de novo. Fora de combate, uma vez a cada 10 segundos | etapas |
| 71 e 72 | Um uso ignora a sobretaxa, de qualquer manifestação ou só de um Vox. O acúmulo continua contando | vazio |
| 73 | Dobra a vazão em uma única manifestação. O saldo continua sendo o limite | vazio |
| 74 e 75 | Aumento da recuperação na meditação e no sono | fração |
| 76 | Dobra a recuperação nos primeiros minutos de meditação do descanso | minutos |

Os efeitos 71, 72, 73 e 76 exigem `maxUses` e recarga por descanso. O jogador prepara 71, 72 ou 73 antes de usar. Preparar e desistir são livres: o uso só é gasto quando o pagamento aproveita o efeito. O preparo fica preso ao talento e à revisão que o forneceram: se essa fonte for removida, trocada de revisão, desautorizada ou esgotada, o preparo não vale mais e nenhuma outra fonte paga no lugar. A manutenção não recebe os descontos 64 e 65.


## Rituais

Aba **Rituais**, em "Importar rituais". É uma lista JSON, e cada item tem:

| Campo | Conteúdo |
| --- | --- |
| `id`, `name`, `translation`, `description` | Identificador, nome, tradução opcional e o que o ritual faz |
| `preparationMinutes`, `executionMinutes`, `energy` | Tempos em minutos e custo em Energy inteira |
| `essentials`, `auxiliaries`, `substitutes` | Listas de componentes. Só auxiliar pode ser trocado, com o talento e o aval do mestre |
| `limits`, `source` | Limites do ritual e de onde ele veio |
| `transferShare` | Só para ritual que passa Energy entre pessoas: a parte que chega, de 0 a 1 |

Importar de novo com o mesmo `id` corrige o ritual. O que já começou guarda os números combinados.
