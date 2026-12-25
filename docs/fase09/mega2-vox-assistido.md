# MEGA2 — Propostas de Vox por indivíduo

A escolha manual comum à seleção continua disponível. O mestre pode alternativamente indicar um pool explícito de até 28 definições convencionais publicadas e um limite entre 1 e 28. Cada indivíduo é avaliado com sua INT base e seus slots normativos, usando `ManualCandidateVox.Prepare` para validar toda definição indicada. Apenas INT insuficiente é uma exclusão recuperável; revisão ausente, conteúdo reservado, acesso racial inválido e demais erros bloqueiam a preparação.

Sorteio uniforme sem reposição entre os elegíveis, ordenados por ID, com stream independente por candidato (`assisted-vox-v1`). A quantidade é o mínimo entre limite indicado, slots e elegíveis; zero é um resultado explícito, não uma falha. A prévia informa elegíveis, limite e exclusões por INT. A escolha não concede uso automático, maestria, Energy, ativação ou aptidão de execução. Não usa gate automático nem amplia catálogo: cada seleção é uma proposta de aprendizado explícito a aprovar pelo mestre.

A confirmação reconstrói a seleção dentro do lock e sela o pool, limite, resultados e versões. Alterações requerem nova prévia. O modo permanece local à confirmação (não integra a receita ou rascunho). Nenhuma técnica inata, Relíquia, Vox original ou técnica racial nova é materializada. Uniformidade é política experimental da proposta, não distribuição universal de conhecimento, avaliação de utilidade ou garantia de capacidade de conjuração.

QA: três fatos unitários novos; cenário PostgreSQL existente ampliado para rejeição de adulteração e confirmação assistida; cenário Chromium N1 ampliado. Sem migration ou mudança nos quatro orçamentos.
