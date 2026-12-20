# ADR0028 — L10: exceções e arbitragem sobre os executores existentes

20/12/2026. Nova autorização do diretor substitui os gates históricos de L10 após confirmar L09 consolidado. Entrada: branch codex/l04-b, HEAD158a03ab04c70171732237cb8a9bb42b7568aec80f4d805fe945e82e765693bf, índice/árvore limpos, manifesto externo e SHA256 do git archive L09 conferidos.

ArbitrationEvidence é extensão opcional e retrocompatível de AssetChange e AssetHistory: Source, Revision, Consequence, Lifecycle, Reversal. Reason continua obrigatório. Operações aceitas: propriedade/restauração, desgaste/reparo, registro/encerramento/aplicação de manifestação, Retomada e Conquista. A evidência é somente texto validado e reservado ao GM; entidade/comando/instante vêm do histórico, autoridade vem de AuditEntry.ActorId autenticado correlacionado pelo comando. Não aceita ator alegado pelo cliente. Controlador é recusado antes de acessar recibos. Evidência não altera semântica, pagamento, pré-requisitos, duração, visibilidade ou limites da operação.

A evidência é conservadoramente reservada. Visibilidade da consequência continua no recurso afetado, com as projeções existentes para GM/controlador/terceiros. Não publicar razão/fonte automaticamente ao afetado. Para reverter, usar operação legítima ou correção em fronteira segura, mantendo auditoria; o texto Reversal nunca é executado. Estados antigos sem a extensão continuam desserializáveis; não exige migração SQL.

R004: EnergyOrigin.Ambient é o discriminador tipado; custo usa Controle1 e nenhum termo de sobretaxa pessoal. Ambiguidade de sobrecarga/Controle próprio não bloqueia exclusivamente pagamento ambiental. CombatValidation passa pela mesma regra. Aprovação e isolamento continuam antes de cobrar, posição é registrada pelo GM e geometria determinada pelo servidor. Saldo pessoal não muda, contador ambiental não é uma reserva paralela; trace de ativação conserva as políticas e custos ambientais. Vazão/aprovação/disponibilidade mantêm contrato do executor atual: nenhuma nova disponibilidade ou isenção universal foi criada.

A suíte Klatka anterior esperava125 para referência100 com Controle pessoal80%. Isso conflita com R004 recuperado; expectativa passou a100 com comentário normativo, sem relaxar bloqueios externo/desconhecido, remoção de isolamento ou proteção de configuração. Logs da falha inicial são preservados. Novos testes cobrem categorias0–4, legado de sobrecarga, combate/crítico sem Eco e zero débito/crédito.

Retomada, propriedades, CA0 e Avatar já têm executores suficientes. Reutilizados e auditados, sem segundo motor ou fichas canônicas. O inventário L10 distingue contratos completos, conteúdo ausente, arbitragem, lacunas técnicas e propostas superadas. Conteúdo conceitual particular continua indisponível.

Validação e limitações atuais no relatório L10. Sem stage/commit/push/deploy ou implementação L11.

Evidência também é gravada em AuditEntry.Arbitration no evento append-only transacional, com autoridade autenticada. Correção por snapshot conserva a auditoria atual mesmo que restaure Assets.History anterior; o teste PostgreSQL verifica o evento persistido e a reversão sem reaplicar desgaste. A DTO pública não serializa AuditEntry.

## L10-QA

Reproduzida em Chromium a evidência ainda marcada após confirmação. Sucesso limpa formulário; falha mantém comando imutável. AssetPanelContext recebe key de campanha e papel para descartar rascunhos reservados na mudança de contexto. Histórico apresenta ArbitrationEvidence tipada; projeção ArbitrationAudit deriva diretamente de CampaignState.Audit, somente GM, sem novo ledger. Registros antigos opcionais permanecem válidos. Auditoria após snapshot conserva ator/instante reais; não inferir entidade quando ausente. Projeção ambiental mostra sobrecarga zero, mesmo compartilhando contexto pessoal; custo e contador originais seguem o motor aprovado.

## L10-QA-HF1 — correlação de correções

AuditEntry.CommandId opcional recebe o ID real do comando autenticado em CampaignService, na mesma transação do evento. Não é AuditEntry.Id. AssetProjection produz ArbitrationAuditView derivada do AuditEntry original e de TableCorrection.InvalidatedCommands. RevertedByCorrections é null para associação legada desconhecida, array vazio para comando conhecido não invalidado e lista de IDs das correções para operação revertida. A projeção não altera justificativa, estado nem ledger. Ausência de invalidação não prova efeito ativo; a UI informa isso expressamente. Apenas GM recebe a projeção. Sem migração SQL: campo opcional no JSON, sem inferir associação retrospectiva.

Teste PostgreSQL passa pelo PreviewTable/Execute/Commit/Read do serviço, com aprovação real, correção e replay de correção/ação original. Confere consequência revertida, preservação exata do AuditEntry (autor/motivo/instante), evento persistido, sigilo e operação posterior independente. Chromium confirma correção real e consulta após reconexão, além do fluxo QA anterior. Caso puro cobre colisão entre IDs de categorias distintas e legado não correlacionado.

A correlação exige também FromRevision < AuditEntry.Sequence <= ThroughRevision. Assim, ID reutilizado fora do intervalo não identifica falsamente outra operação. A associação legada sem CommandId continua desconhecida. A execução integral anterior ao reforço foi interrompida e seu log preservado; não integra a contagem final.
