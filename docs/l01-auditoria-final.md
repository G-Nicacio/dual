# L01.6h — Auditoria de integridade do impacto e fronteira de aceite

16/12/2026. Diretor informou que toda a verificação integrada de L01.6g passou; resumo detalhado e exit não recebidos. Previsão anterior: 344 .NET, 10 Node, 39 Chromium. Base reconstruída dos patches, sem sincronização byte a byte da formatação Windows posterior. Sem GO L02.

## Defeito encontrado por inspeção

`CombatMath.Allocate` usa maior resíduo, ordem de índice em empate e adiciona a parte fracionária ao primeiro índice. Para duas parcelas resolvidas de 1 e HP atual 1,5 (decimal válido), o rateio anterior atribui 1,5 à primeira e 0 à segunda, produzindo overkill -0,5 na primeira e dívida solar/curável incorreta. Total de HP permanece correto; parcela individual não. A fórmula foi reproduzida em modelo Python, não em runtime .NET. O caso de três parcelas de 1 e HP 2,5 também é coberto.

Correção exclusivamente em `CombatImpactRules`: conservar o rateio legado válido, limitar cada parcela ao próprio valor resolvido e devolver o resíduo faltante às parcelas com capacidade restante (maior déficit proporcional, depois índice estável). Conferir soma exata e limites antes de entregar candidato. Não alterar `CombatMath.Damage`, o floor ofensivo, HP total, mitigação ou quantidade de testes de sobrevivência. Essa extensão técnica do rateio convencional evita dívida por dano inexistente; não decide empate de autoria/kill, nem a política de atribuição de frações de múltiplos impactos de Trwanie (D13.5). Não reescrever parcelas históricas.

## Fronteira de L01

| Responsabilidade | Evidência | Limite preservado |
|---|---|---|
| Proveniência/escopo | ActivationTrace, políticas, revisão e fingerprint, ImpactParcelTrace | Legado não recebe origem presumida |
| Pagamento e resolução | ManifestationPaymentRules, ManifestationCommitRules, serviço Assets | Arbitragem GM explícita; não equivale a ataque automático |
| Tempo e fim | ManifestationLifecycleRules, ManifestationScheduleRules, ResourceTime | Segundos, manutenção simples; agendas por turno/rodada dependem de adaptador e decisões temporais |
| Ação e dano | CombatActionRules, CombatImpactRules, ManifestationCombatRules | Candidato interno restrito; não autoriza acesso, não resolve rolagem, reação, geometria, Eco ou natureza por conta própria |
| Persistência e replay | ManifestationTransactionTests, ManifestationReceiptCompatibilityTests | Caminhos administrativos reais; composição interna de combate não exposta por API |
| Projeção/correção/transporte | ManifestationCorrectionTests, assets.spec.ts (L01.6g) | Marcadores reservados e arbitragem sintética; sem conteúdo real |
| Gates | CatalogGateRules, CatalogEvidenceRules | Sem fornecedor persistido de evidência ou habilitação automática; adaptadores devem integrar autoridade e acesso antes de uso real |

Dois casos .NET adicionais preparados para HP fracionário, conservação de soma, origem e restrição solar; não executados aqui. Aceite previsto após correção: 346 .NET, 10 Node, 39 Chromium (395). Confirmar contagens e zero skips/exit pelo Windows. O próximo checkpoint deve decidir se os contratos genéricos delimitados são suficientes para começar L02; não apresentar motor automático completo como entregue. Sem alteração de cânone, sem importação de talentos, sem aprovação das sete arestas propostas, sem L02, push ou deploy.

## Retificação após execução Windows de L01.6h

O log real registrou 149 aprovados, 1 falha e 0 skips. A teoria com HP 2,5 recebeu dano final 2, não 3. A causa identificada por inspeção está antes do clamp: `CombatMath.Damage` recalcula parcelas bloqueáveis mesmo quando o bloqueio não reduz nada. Três parcelas unitárias passam por `3 * (1 / 3)` em decimal, e o total pode ficar imediatamente abaixo de 3 antes do floor. O hotfix evita essa redistribuição quando `afterBlock == blockable`; não altera a fórmula de bloqueio efetivo, mitigação ou floor. O caso que falhou continua com a expectativa 2,5. Novo teste cobre ausência de bloqueio, bloqueio malsucedido e meio bloqueio; outro testa a proteção de parcelas resolvidas fracionárias no contrato interno.

Retificação do modelo anterior: a simulação Python de L01.6h não reproduziu fielmente a reordenação dos resíduos feita por `CombatMath.Allocate` após os incrementos inteiros, nem a etapa decimal anterior ao floor. Os números 59.380/14.668 não demonstram regressões reais no C#. Com os valores racionais unitários do exemplo, a reordenação produz [1, 0,5] e [1, 1, 0,5], respectivamente. A defesa de limites permanece útil para parcelas resolvidas fracionárias admitidas pelo contrato interno (ex.: 0,3 e 0,7 somando 1). Não se afirma que o exemplo anterior reproduzia o defeito no motor real. O hotfix não aborda possíveis resíduos decimais durante bloqueios efetivos; essa fronteira deve ser auditada separadamente. Contagem atual prevista: 348 .NET, 39 Chromium, 10 Node; aguardando execução Windows. Sem GO L02.

## L01.6i — Bloqueio efetivo e fronteira de correção

Diretor confirmou sucesso do hotfix, sem resumo detalhado. L01.6h original falhou e não pode ser contabilizado como aprovado isoladamente. Registrar o patch original, o ajuste xUnit2031 e o hotfix em conjunto. Repetir a suíte integral, incluindo os casos que falharam e todos os testes de combate.

- A regra normativa de bloqueio (`01_REGRAS_NORMATIVAS.md`, seção combate, pipeline e margem única) permanece idêntica. Usar fator comum `afterBlock / blockable` e conservar a soma bloqueável antes das mitigações. Corrigir resíduo decimal em índice estável, limitado à própria parcela positiva; imunidade e dano não bloqueável não recebem resíduo. Se não for possível conservar a soma, recusar candidato. Dano bloqueado deriva da diferença normativa. Não alterar o floor, nem definir nova atribuição de autoria/overkill para Trwanie. Três casos de teste preparados: meio bloqueio, bloqueio com margem e fator periódico, todos combinados com limiar estrito e parcela imune/não bloqueável. A correção é delimitada a bloqueio; não certifica precisão arbitrária de todos os estágios numéricos e valores extremos.
- `TableRules.SafeBoundary` passa a usar a mesma seleção de consequências de `AssetEngine` e `ManifestationCommitRules`. Um ramo incompatível com o resultado já fixado não é uma consequência pendente. O teste existente de falha/sucesso verifica bloqueio antes e fronteira segura depois da única consequência elegível. Não marcar efeitos não executados como aplicados; não liberar reação/descanso/decisão pendente.

Previsão cumulativa, não contagem verificada: 351 .NET, 39 Chromium, 10 Node (400). Exigir resumo real, zero falhas/skips e exit zero. A composição automática de combate e evidência persistida dos gates permanecem desabilitadas para poderes reais; o checkpoint deve explicitar essas dependências antes de solicitar GO L02. Sem novas regras, importação, L02 ou publicação.
