# ADR 0005 — Catálogos, patrimônio e propriedades

15/12/2026 (America/Sao_Paulo). Fase 03 aprovada por Dot e pelo diretor; somente fase 04 autorizada. Commits locais periódicos, com mensagens em português, autorizados pelo diretor. Sem push/deploy ou fase 05. Referências autorais reservadas preservadas localmente fora dos commits; documentação de engenharia não inclui fichas canônicas.

## Estado e autorização

`CampaignState.Assets` opcional reúne catálogos, almas, titularidades, Relíquias, vínculos, cópias de itens, propriedades, instâncias, janelas de revisão e histórico. Migração 005 apenas acrescenta `Assets:null` ao legado, sem criar itens, lore ou recursos. Migrações 001–004 preservadas. Nenhuma dependência de aplicação nova.

`CampaignAction.Assets` reutiliza autorização/revisão, recibos por ator/campanha/comando, snapshot, evento `assets-1`, auditoria e outbox transacionais. `/asset-preview` é autenticado, exige CSRF, não grava nem paga e devolve a projeção do espectador. Confirmar refaz as validações. Importação recusa o lote inteiro na primeira falha segura; a prévia válida mostra contagens e consequências antes da confirmação.

Mestre administra definições, relações, integridade, propriedades, janelas e arbitragem. Controlador apenas move/consome suas próprias cópias, usando a revisão da ficha; não transfere dono nem injeta resultados, estoque, propriedades, permissões ou identidade de ator. Autorização precede recibo: revogar controle impede replay de um comando antes legítimo. Campos desconhecidos são recusados pelo JSON do servidor.

## Catálogos e manifestações

`ItemModel`, `ManifestationDefinition` e `PropertyDefinition` são tipados, com fonte e revisão. Lotes são aditivos; mesma identidade/revisão é imutável, inclusive quando referenciada por instâncias. Revisão nova não reescreve modelos/copias/efeitos anteriores. Catálogos canônicos começam vazios; rascunho não autoriza criação de item ou manifestação automaticamente.

Manifestação contém origem, acesso/requisitos/conhecimento/elegibilidade/maestria distintos, ativação/ação/gatilho/recitação/interrupção/falha, políticas de pagamento/manutenção, recursos/usos/cooldown, alvos/alcance/área/linhas, resolução/atributos/CD/defesa, efeitos ordenados por resultado, duração/tick/término/acúmulo e apresentação. Herança usa ID/revisão do pai com overrides explícitos de grupos; ciclos, referências ausentes e exposição de pai reservado são rejeitados. Mecânica não é código executável.

Uma janela de revisão (`CatalogScope`) fixa IDs/versões antes dos registros. Edição do catálogo não muda a instância ativa nem o próximo uso nessa janela (P008). Encerrar a janela permite fixar versões posteriores; não é implementação de encontro/combate. Instância guarda caster, vínculo, alvos, contexto/parâmetros, custos efetivamente pagos pelo motor da fase 03, início/fim/status, fonte, efeitos fixados e dependências. Não recebe custo pago como resultado do cliente.

Registro nesta fase é manual e justificado; não rola acerto, resistência, disputa ou poder canônico. O mestre aplica consequências já suportadas em etapas ordenadas, com prévia/confirmacão e bloqueio de reaplicação: dano/cura pelo ledger da fase 03, ajuste energético limitado à reserva, condição anatômica registrada, propriedade autorizada e desgaste/reparo. Cura exige escolha explícita de parcelas. Condição de combate, movimento, entidade/acesso e consequência conceitual ainda não suportados exigem reconhecimento manual, sem simular sua execução. Durações por turno/evento permanecem dados para integração da fase 05; a fase 08 executará as manifestações canônicas.

Resultado manual é fixado no registro (`manual`, `success`, `failure`, `critical`); a composição seleciona somente as etapas desse ramo, além de `always`/`manual`. Crítico inclui etapas de sucesso, sem multiplicador de dano implícito. Não aplica etapas de sucesso e falha em conjunto. A decisão pertence ao mestre neste fluxo de arbitragem; não aceita resultado de jogador nem executa rolagem antecipada.

## Técnicas, almas e Relíquias

Técnica tem identidade única. `TechniqueOwnership` aponta técnica → alma, convencionalmente uma por alma; a exceção de Frederick é concessão explícita do mestre, sem hardcode de personagens. Alma relacionada a personagem e alma original de Relíquia são distintas; a identidade de uma alma já relacionada fica fixada. Selamento continua explícito, sem novos pactos editáveis.

Relíquia aponta à alma original, que usa a mesma relação de propriedade da técnica. Vínculo ativo dá acesso à mesma técnica, sem cópia; registra início/fim, portador, forma personalizada, manifestações, consentimento, Liberação e notas. Uma Relíquia não tem dois vínculos ativos. Não se inventou um limite universal adicional de Relíquias por portador. Troca exige encerramento e novo vínculo, mantendo ambos e a identidade da Relíquia. Reserva da Relíquia é texto narrativo reservado, sem segunda barra operacional; pagamentos usam o portador.

Retomada exige booleano de elegibilidade, titular comum e alma destinatária com exceção autorizada; uma técnica de alma original de Relíquia é recusada. Move a relação do mesmo ID e registra alma anterior/nova no histórico. Acesso/classe derivados são reconciliados sem mexer em nível, XP ou saldo. Manifestações dependentes encerram; independentes só sobrevivem se a definição fixada autorizar e permanecem consultáveis pelo controlador sem devolver acesso à técnica.

`ManagedTechniqueAccess` passa a derivar inata/Relíquia das relações explicitamente registradas; concessões legadas independentes são preservadas até que sua fonte seja gerenciada. Não remove outros acessos sobrenaturais nem progresso histórico. Liberação exige consentimento; retirar consentimento com Liberação ou manifestação dependente ativa fica bloqueado até resolução explícita (P11). Encerrar uma Liberação reconcilia dependências declaradas. Direito de Conquista é registro distinto, com propriedade e exceção autorizada; não implementa automaticamente CA/consequências da fase 05.

## Inventário

Correção posterior solicitada pelo diretor: [ADR0006](0006-inventory-integrity-fix.md). Equipamento é uma peça por cópia; somente consumível/munição empilha. Integridade vigente é a fonte operacional única durante a escrita, com destruição persistente quando chega a zero.

Modelo e cópia são entidades separadas. Cópia fixa modelo/revisão, dono, posição/slot, integridade, unidades, munição, peso conhecido e histórico. Quebrar/reparar/mover/consumir uma cópia não altera outra ou o modelo. Zero destrói; reparo e escrita de integridade não ressuscitam cópia destruída. Consumo decrementa unidades uma única vez por comando confirmado; efeitos específicos de poção/munição não são inferidos do nome.

Armas guardam família, dados, atributos permitidos, alcance/mãos/requisitos/efeitos; armaduras/escudos guardam bônus/mitigação/restrições. Raridade de arma fornece +0..4 no acerto sem aumentar dados. Integridade omitida no lote (sentinela 0) é normalizada em 100/200/400/800/1600 conforme raridade; integridade específica explícita permanece configuração versionada com fonte. O jogador recebe apenas faixa qualitativa atual; valor exato, histórico e motivo do desgaste ficam reservados. Mudança de integridade dentro da mesma faixa não altera sua projeção/revisão.

Carga usa FOR efetiva ×2/×5/×10, soma peso conhecido×unidades e distingue confortável/meio movimento/não transportável. Peso ausente torna o cálculo incompleto (P03), sem supor zero. Overflow de soma é recusado sem mutação; tetos numéricos não representáveis em legados são apresentados como não calculáveis, exigindo arbitragem. Regras de interação têm ajuda na UI, mas gasto de ações/turnos, equipar para bônus de combate, slots físicos especiais e munição por ataque dependem da fase 05. Sem preço/crafting inventado.

## Propriedades e cálculos

Definição tipa chave, domínio/unidade, aplicabilidade, comportamento ao apagar e visibilidade. Referência aponta a um campo autorizado existente (seis atributos, peso, integridade) ou possui valor independente pertinente à entidade. Registro aceita personagem, item, Relíquia, manifestação, construção e cenário, sem inventar uma propriedade para cada campo. IDs, dono, permissão, papel, revisão e “vivo” não são bindings manipuláveis. Chaves intrínsecas exigem sua referência correta e um campo não pode ter duas referências.

Apagar marca indisponibilidade sem destruir investimento/original. `AttributeDerived.Available=false` distingue ausência de um zero convencional: contribuição e MOD ficam omitidos; não se chama log(0). CON indisponível mantém a parcela de HP do nível, e teto retornando não ressuscita. Escrita temporária é overlay separado, aplicado ao valor atual, sem sobrescrever investimento ou modificadores; restauração consulta as camadas então vigentes. No conflito ainda não definido de múltiplas escritas, a referência única recebe a próxima alteração explícita auditada do mestre, sem empilhamento implícito (P16).

Peso e integridade usam o mesmo campo/overlay consumido pelas projeções e cálculos. Desgaste durante escrita de integridade atualiza a contribuição vigente e o dano na origem; restauração não repara o dano ocorrido. Dimensionalidade usa correção padrão 3; escrever 3→2 passa pelo domínio numérico. Peso→“morto” falha antes de qualquer mutação. Apagar+Escrever é um único comando atômico.

Expiração ficcional usa a infraestrutura cronológica da fase 03, antes de manutenções no mesmo instante, e pode parar para arbitragem se ameaçar HP. Estados conceituais não suportados ficam marcados como consequência manual. P15/P16 não viram novas regras universais: ação fisicamente impossível continua dependente de validação do futuro motor; não se cria ataque com atributo ausente.

## Projeções e validação

Allowlist única para HTTP/exportação/hub: inventário apenas de fichas controladas; integridade qualitativa; técnicas/Relíquias conforme visibilidade e acesso; fontes de alma original, personalidade/história/mundo interior, titularidades, políticas reservadas, estado completo e motivos somente mestre. Definição pública não pode herdar uma reservada. Propriedade de integridade exata não oferece atalho de leitura ao jogador. Revisões por ficha usam diferenças da projeção autorizada, incluindo expiração de propriedades e mudanças de acesso. Prévia aberta desaparece na revogação, e reconexão revalida a projeção.

Rastreabilidade P001–P008, regressões de permissões/recursos, concorrência/rollback e resultados reais ficam em [progress.md](../progress.md). P01/P02/P03/P11/P15/P16 e demais pendências permanecem explícitas. Hartowanie e seu conteúdo das fases 05/08 foram preservados. Docker e CI remoto não observados nesta rodada.
