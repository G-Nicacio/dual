# G09-MEGA2 — Avatar: confirmação N1–N6

Baseline AvatarMaterialization: 1986 testes, 278 caminhos.

- PrepareLocked mantém GM real, fronteira segura, revisão da campanha e do rascunho e replay canônico. N7–N10 continuam bloqueados antes da confirmação.
- InitialAvatars no request reafirma exatamente as escolhas salvas dos slots selecionados. AvatarCommand é obrigatório, não vazio e distinto da correlação prospectiva (verificação em Materialize). O mesmo ID deve constar no commit. A aquisição real é incluída na linha preparada e no selo; nenhum ID de prévia é persistido como aquisição. Prepare não grava ou reserva nada.
- O adaptador reconstrói autoridade dos talentos, materializa a ficha e usa o registro convencional da Relíquia já revalidada, se houver. O commit existente grava ficha, vínculo, história de ativos, auditoria e recibo idempotente atomicamente. Não cria Inata, aspecto ou manifestação.
- Os slots consumidos são obtidos exclusivamente do armazenamento sob lock; são preservados como histórico, sem captura ou reconstrução de autoridade. Cópia de revisão consumida é recusada. Novas prévias e cópias permanecem estritas.
- Isolamento restrito a Relíquias de Avatar: indisponibilidade, identidade não verificada ou mudança do fingerprint. Preserva linha/plano histórico, sem captura. Se não sobra slot válido, recusa; a seleção de qualquer slot inválido é recusada integralmente.
- O diagnóstico usa RelicFailures. As flags históricas de Pending permanecem por compatibilidade com rascunhos. A leitura de prontidão continua diagnóstica, sem substituir Prepare.
- Bloqueio conservador de Vox inicial no adaptador, não uma proibição canônica. Mantidas as restrições de classe homogênea por lote, aspectos, Eco, imortalidade, N7–N10 e catálogo experimental. Interface não alterada.

QA adicional: três confirmações PostgreSQL (Avatar Marcial N6, Sobrenatural N1 e híbrido divino no Desconhecimento N6), incluindo troca do comando, selo, GM, idempotência, ausência de reserva e reuso de slot; dois casos de isolamento (Relíquia alterada/ocupada, A confirmado, B+C recusados atomicamente e C confirmado). Execução C#/format/Chromium depende do DEV.
