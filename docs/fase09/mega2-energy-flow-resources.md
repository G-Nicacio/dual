# G09-MEGA2 — EnergyFlowResources (integração parcial, experimental)

Baseline EnergyFlowFoundation: 2272 testes homologados, 321 caminhos. Sem alterações nas definições, fórmulas, revisão, efeitos ou pré-requisitos EN06–EN09. As revisões continuam bloqueadas para importação, autorização operacional e geração; não editar o catálogo nem fabricar autoridade em DEV. O cálculo experimental aditivo e a composição com Doskonalosc estão sujeitos a playtest. Não há migração SQL.

## Fatia integrada

- `EnergyRules`: overloads que recebem o snapshot corrente para `Derive`, `Pay`, `KnownCost` e `Project`. Os overloads sem campanha continuam equivalentes aos legados; não alteram o cálculo convencional. O snapshot é usado para resolver os pins e a cadeia autorizada, não para persistir um fator de vazão. Não duplicar o núcleo de pagamento.
- `SheetRules.Project`, `CombatProjection.ControlledStateFingerprint`, `RacialArsenalProjection` e `TrwanieAccess`: contexto da campanha na projeção. O fingerprint de estado controlado recebe a projeção corrente; **não** é ainda a revisão do `CombatValidation.PaymentFingerprint` de ataque.
- `ResourceEngine.Pay`: autorização corrente na cobrança manual. `ResourceTime.ProcessEffect`: autorização corrente em cada vencimento, inclusive grupos simultâneos, mantendo pausa, atomicidade da fronteira, ordem e políticas pinadas. `RacialArsenalExecution.ProcessEffect`: manutenção racial existente.
- `HartowanieLifecycleRules` e `TrwanieCombatRules`: ativação e manutenção usam a campanha da operação. `DivineMaintenanceRules` usa o mesmo snapshot para candidatos individuais e simultâneos; `DivineMaintenanceBoundary` revalida oferta e escolha com o contexto corrente; `RacialBoundaryRules.Guard` usa o mesmo contexto para estimar encerramento de Trwanie. Sem mudanças na ordem solar, corrosão, ascensão, liquidação de HP ou relógio.
- `ReviewedEnergyFlow.Acquired`: atalho quando não existe aquisição do ID, evitando procurar revisões e fingerprints desnecessariamente; não altera requisitos da cadeia.

## Regressões adicionais (6 casos C#)

Quatro casos de projeção GM/controlador e ResourceEngine.Pay com autoridade sintética completa ou revogada EN06/07/09; uma manutenção temporal simultânea cobrada em 5 s e pausada sem débito parcial no segundo vencimento após revogação; uma oferta Hartowanie–Trwanie recomputada após revogação, preservando HP congelado e escolha. Fixtures deliberadamente sintéticas, não evidência de aquisição válida na campanha. Não são testes transacionais de revogação de uma revisão importada. Os 19 casos anteriores são preservados. 104 testes Node locais; compilação, formatter, C#, lint e Chromium aguardam DEV.

## Inventário de trabalho restante (não declarar encerrado)

Busca atual `rg -n 'EnergyRules\.(Pay|PayRegeneration|PrepareJointStrahl|Derive|Project|KnownCost)\(' src --glob '*.cs' --glob '!**/*Tests*/**'` retorna 58 linhas (uma linha pode conter mais de uma chamada). Revisar também chamadores indiretos dos adaptadores. Separar acessos a Reserve/Control/custo, que não dependem da vazão, dos que consultam Limit. Não substituir helpers de reserva ou controle indiscriminadamente.

1. Combate e movimento: `CombatValidation.Payment` e `PaymentFingerprint`, `CombatAttackResolution`, `CombatTurns`, `ArenaRules`, `SpatialExecution`, `Campaigns`, `ArenaCommands`. Validar reabertura, preview, commit, custo alterado e revogação, inclusive quando o custo não muda mas a disponibilidade muda. Não serializar autorização privada em views públicas.
2. Manifestações: `ManifestationPaymentRules`, `AssetEngine`, `ImpositionRules`, `VoxInstantRules`, `VoxOriginalExecutionRules`, `VoxOriginalAutomaticRules`, reações, recitação, liberações e revalidações indiretas. Preservar custos e acesso.
3. Racial: `RacialArsenalCommands/Structures/Reactions`, `RacialBastionRules`, `RacialInterruptionRules`, `RacialReflectionRules`, `RegenerationRules/RegenerationCombatRules`. Revisar as ativações além das manutenções migradas. Doskonalosc paga antes de conceder efeito. `SolarExposureRules`, `RacialResurgenceRules` e helpers de controle/reserva precisam classificação explícita; não inventar consumo de vazão onde não existe.
4. Strahl: `StrahlRules`, `StrahlSalvoRules`, `StrahlVariantRules`, `PrepareJointStrahl`, adaptadores e fingerprints. Preservar IgnoreLimit e liquidação vital conjunta, inclusive fixtures.
5. Geração: `CandidateResourceInitialization`, `CandidateTalentGeneration`, `CandidateCapabilityGeneration`, `CandidateCanonicalSheet`, `ManualCandidateVox`, `ResurgencePeakReturn`, `GenerationStarterConfirmation`. Autoridade prospectiva e selo devem usar mesma vazão, sem alterar streams anteriores. EN08 permanece isolado até integrar checks contextuais autorizados. Testar reconexão e revogação sob lock real após permitir instalação em entrega própria.

Até todos os caminhos sensíveis e regressões estarem fechados, não habilitar `IsExact` global para as quatro definições, não criar aquisição real, não promover ao catálogo e não abrir N7–N10. O catálogo padrão continua 24 e piloto de mobilidade 35.
