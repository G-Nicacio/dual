# G09-MEGA2 — Interface autoral dos Profanos

Baseline: ProfaneConfirm HF1, 1.840 testes homologados e 235 caminhos verificados.

- Preset explícito `profane-authored`, N1–N6, sem sorteio de origem. Cada slot exige fonte da transformação, Inata narrativa própria (nome/conceito, descrição e limitações opcionais) e Relíquia existente distinta, com forma personalizada e consentimento atestado. A prévia não reserva nem cria ativos.
- `InitialProfanes` acompanha todas as receitas de prévia, regeneração, alternativa assistida, transferência e salvamento. `ProfanePlans` vem do servidor. A revisão salva preserva a receita; duplicação local e edição estrutural após salvar ficam desabilitadas neste adaptador. A cópia histórica do servidor continua sujeita aos gates existentes.
- Prepare e Confirm enviam a declaração integral salva somente dos slots selecionados e reafirmados explicitamente. O relatório integral exibe os dois acessos. `RelicFailures` bloqueia a seleção inválida sem bloquear a revisão de outros candidatos. A confirmação e o diagnóstico de consumo continuam autoritativos no servidor. Não há aprendizado inicial de Vox neste adaptador, sem inferência canônica sobre a raça.
- Templates portáteis não aceitam nem exportam este preset, e exportações parciais selecionadas não incluem as declarações privadas. Não há mudança de C#, schema, catálogo, regras autorais ou timeout.
- QA: cinco testes Node de validação, seleção, isolamento e portabilidade; dois cenários Chromium reais (N1 e N6) de lote com três candidatos. A é confirmado via UI, B sofre alteração pela API, mesmo rascunho revalidado, B+C bloqueados, C confirmado. Verificam ausência de reserva, titularidade original, duas Inatas próprias e ausência de manifestação/instância. Ocupação por outro rascunho permanece coberta por PostgreSQL.

Validação local: 24 testes documentais e 62 testes web. Build, lint e Chromium aguardam DEV.
