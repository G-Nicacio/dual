# L09-QA-HF2 — encerramento

Entrada:114 caminhos conferidos por SHA256, zero divergências, índice vazio, HEAD9dc6477. Snapshot independente .tools/l09-qa-hf2-received preserva HF1.

Reprodução runtime antes da correção confirmou dois aliados pagando Energy e reação para um deslocamento; executor usa uma contribuição. Evidência l09hf2-reproduction-confirmed.log e fonte preservada fora da suíte. Correção e auditoria localizada: [ADR0027](decisions/0027-l09-qa-hf2.md). Três casos novos cobrem contribuição única, reação sem cobrança, resultado físico, reconexão, projeção não vazia e recusa/perda de acesso do primeiro. Expectativa anterior de oferecer segundo aliado após Kotwica foi legitimamente superada. Infraestrutura PostgreSQL de concorrência/replay/outbox e Chromium anteriores preservada.

Homologação integral: 1172 .NET/PostgreSQL +10 Node +82 Chromium = 1264 aprovados; zero falhas/pulos; exit0. Comando: pwsh -NoProfile -ExecutionPolicy RemoteSigned -File ./scripts/verify.ps1 -RequireDatabase -EndToEnd. Build, formato global, seed sintético, lint, TypeScript e bundle aprovados. Bancos UTF8 descartáveis dualidade_l09hf1_test_utf8 e dualidade_l09hf1_ui_utf8, exclusivos do QA, sem bancos reais. Condições do aceite cumpridas; consolidação local expressamente autorizada pelo diretor.

Aceite condicionado do diretor autoriza consolidação quando correção e homologação forem aprovadas. Manifesto final .tools/l09-qa-hf2/ identifica todos os caminhos selecionados, hashes, patch e logs. Checkpoint final será exclusivamente git archive HEAD, com hash e manifesto externos em Downloads/Dualidade/Checkpoints; o manifesto externo registra o commit completo e o estado Git após consolidação, evitando circularidade.

Handoff L10: L09 consolida os recortes homologados dos arsenais e suas integrações. Preservar limitações HF1: efeitos manuais sem elegibilidade, geometria não solucionada com arbitragem, redução pessoal fixa composta sem distribuição própria, Expert nos recortes já delimitados e Atletismo alto sem corte/CD autorais. L10 apenas planejamento de exceções/arbitragem e contratos aprovados; implementação exige nova sessão. Cronos/Thalya permanecem discussão, sem fichas ou pacto sobrenatural antigo.

## Frase pro Gustavo entender

Só a primeira Kotwica válida protege aquele deslocamento; ninguém paga por uma segunda proteção que seria descartada. O restante do L09 aprovado foi preservado.
