# Mapa de telemetria R16 — preparação, sem Analytics

16/12/2026. Fonte: pacote03,29 seções de métricas e seção30 de entregas; D13 e AN01–07 de02. Aceito como **escopo futuro**, sem promover toda fórmula proposta a regra nem criar schema estatístico/counters/agregador/dashboard nesta revisão.

| Evidência atual | Representação existente | Gap / fornecedor futuro |
|---|---|---|
| `Domain/Combat.cs`: CombatEvent/DamageResolution | Sequência/comando/ator/alvo/tempo, dados/crítico/Eco, bruto/tipado/bloqueado/mitigado/prevenido/final, efetivo/overkill/anatomia | Instância distinta da ficha-base/template/build; controlador/preset+versão por ação. Fornecedores futuros participação/bots/simulação, sem criá-los agora. |
| `Rules/CombatAttackResolution.ApplyDamage` | HP/parcelas; tiposSolar/Cursed/convencional | Tipo≠natureza/origem divina. L01/L04–L07/L09 fornecerão cadeia/proveniência por capacidade, reflexão/deferimento sem dupla contagem. |
| `Domain/Assets.cs`: ManifestationInstance | Fonte/revisão fixada, vínculo, arbitragem/ordens/resultados | Não executa recitação/forma/Expansão; L01/L03/L08 fornecerão compromisso/tentativa/fim quando autorizados. |
| `Infrastructure/CampaignStore` | Auditoria transacional/eventos/outbox | Reusar journal; nunca segundo log estatístico concorrente ou Analytics como autoridade. |
| `Rules/TableRules.Restore` | Correção/comandos invalidados, RNG consumido e permissões/revisões atuais preservados | Agregados futuros invalidam/reconstroem por causalidade, sem recontar anulados; AN07/T004. |
| `Application/ProjectionStream` | Sequência por visão autorizada/ressincronização | Cache/contagem/filtro/busca/exportação/agregado também autorizados; sem revisão global por estatística. |
| R1/R2 atuais | XP histórico separado da maestria, marco, categoria permanente/pagamento/refund do golpe | Sem métricas automáticas de aprendizagem/Dosk. Custos bruto/líquido/refund/origem explícitos nos lotes futuros, sem inventar dados ausentes. |

## Fornecedores futuros

| Lote | Contrato / critério |
|---|---|
| L00/L01 | Fonte/revisão/executor/eligibilidade separados; instância/compromisso/causalidade comuns; fixture não concede acesso real. |
| L02/L03 | Orçamento global/estado/pausa e cronômetro autoral; erro/interrupção sem inversão/retomada; conhecimento/slots autorizados. Sem áudio obrigatório. |
| L04/L05 | Custo vital≠dano inimigo; disparo antes do óbito. Prevenção por etapa: bruto1000, armadura25%=250; Hart40%sobre750=300; final450, total550(AN01). Não atribuir550 todo aHart. |
| L06 |400/200/150 contraHP300: efetivo160/80/60, overkill240/120/90. HP agregado único750, origem individual; maior contribuinte recebe down/kill, empate/frações B(AN05). Sem perdaHP ao armazenar. |
| L07 | Origem/restrição, sol/regen/corrosão, dano suprimido no caído e duração sem backlog; custo/cura efetiva/anatomia distintos. |
| L08–L10 | Consentimento atual≠ativação anterior; vínculo/técnica/maestria; contador/CD/lesão separados; reflexão e arbitragem versionadas. |
| L11 e futuras09–11 | Importação aprovada por definição; identidade por instância de bot/clone, ficha persistente, template/build, controlador+versão por ação, campanha/sessão/run/seed/versões isoladas. Nunca misturar campanha real e simulação(AN06/07). |

## Atribuição aprovada e limites

D13: down≠kill; comum configurado morre0 e gera ambos, importante usa sobrevivência até morte efetiva. Estado atual não contém essa classificação: não inferir NPC=comum nem mudar sobrevivência por telemetria(AN02). Kill para responsável pela morte; derrubador recebe down/assist se outro executa(AN03). Assist exige contribuição efetiva sem mínimo, uma por contribuinte/eliminação e várias categorias. Janela causal/empates/frações seguem P17.

Reflexão credita dano/kill ao refletor e custo/uso ao originador, cadeia preservada(AN04). Ação multialvo paga custo uma vez, não por alvo. Ressurgimento não apaga morte verdadeira. Pesos/preços/munições ausentes indisponíveis; zero é observação, N/A inaplicável. Estimativa/conceito não é fato observado.

T001–T006, AN01–07 e X08 continuam futuros em seus componentes. Regras aprovadas não autorizam módulo novo. **Nenhum lote08(nemL00/L01),09–12 ouAnalytics autorizado agora.**
