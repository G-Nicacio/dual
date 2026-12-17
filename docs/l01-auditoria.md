# L01.6a — Auditoria técnica antes do aceite

16/12/2026. Diretor informou sucesso dos comandos L01.5; logs detalhados ainda não recebidos. Base reconstruída dos patches, não cópia byte a byte do Windows após formatação. Sem GO de L02.

## Regressão encontrada por inspeção

`CampaignService.Execute` calcula o fingerprint de `JsonSerializer.Serialize(command)`. No ZIP original `TimedResourceEffect` terminava em `PropertyId`; L01.3b acrescentou `ManifestationInstanceId` nulo sem omissão. O comando de registro temporal legado, se repetido, passaria a ter outro fingerprint e poderia receber `idempotency_conflict`. Não houve reprodução dessa falha em .NET neste ambiente.

A correção omite somente o novo campo quando nulo. Para recibos já gravados durante L01.3b–L01.5, aceita adicionalmente a forma transitória exata do JSON, apenas em `Resources/RegisterTimedEffect` sem vínculo. A autorização continua antes da leitura do recibo; o fallback não aceita vínculo forjado, parâmetros diferentes ou novo comando. Não modificar recibos em produção. Dois casos preparados: formato original versus vínculo novo; replay das duas formas de recibo PostgreSQL, parâmetros alterados e ausência de novo estado/evento/outbox.

## Matriz de fechamento (plano L01, contrato geral e fase08)

| Critério | Evidência na implementação | Situação |
|---|---|---|
| Proveniência e versão fixada | `ActivationTrace`, escopo, fingerprint, políticas e alvos | Implementado para arbitragem manual; legado sem inferência |
| Prévia, pagamento e efeito atômico | `ResolveManifestationImmediate`, mesma transação e outbox | Implementado para dano/energia fixos; não é ataque automático |
| Revisão, recibo e concorrência | `ManifestationTransactionTests`, correção acima | Testes anteriores informados como aprovados; compatibilidade nova a executar |
| Agenda, duração e manutenção | `ManifestationLifecycleRules`, `ManifestationScheduleRules`, `ResourceTime` | Recorte interno em segundos, persistido em fixture; não há comando de ativação agendada |
| Sigilo, correção, reconexão | Projeção compartilhada, `ManifestationCorrectionTests` | Testes informados; falta transporte específico para novas operações |
| Custo de ação, dano/defesa e janelas | Contratos manuais existentes e motor de combate 05–07 | Integração genérica ainda não entregue; não tratar arbitragem como ataque |
| Habilitação e gates | L00, diagnóstico reservado e conteúdo bloqueado | Não há caminho automático aprovado; integração futura deve negar por padrão |

Não declarar L01 concluído apenas por testes verdes: ciclo agendado invocável e contratos comuns de ação/dano/integração ainda requerem revisão e implementação delimitada antes de aceite. Sem antecipar adaptadores raciais ou números autorais; agenda por rodada/turno e colisões específicas devem respeitar contrato próprio. D01/P01 e proposta de sete ajustes da árvore seguem pendentes. Paralelismo Chromium permanece serial por decisão do diretor.

## Verificação

Dois novos testes C# preparados; executar no Windows com bancos descartáveis UTF-8, formatador e `verify.ps1 -RequireDatabase -EndToEnd`. Previsão após correção: 318 .NET, 10 Node, 38 Chromium (366 total), sem falhas ou skips. Confirmar números efetivos pelo log, sem inferir aceite. SDK .NET/PostgreSQL indisponíveis ao Leo. Sem push/deploy.
