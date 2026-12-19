# ADR 0020 — Trwanie: ciclo convencional, Expert e Mestre

## L06-QA.3 - aceite integrado

L06 (Trwanie) homologado no DEV e aprovado para consolidacao local pelo diretor. Base anterior `d833dfa`, branch `codex/l04-b`. **904 .NET/PostgreSQL + 10 Node + 64 Chromium = 978 testes aprovados, zero falhas/pulos**. Build, formato global, lint, seed sintetico e bundle aprovados. [Relatorio final](../l06-qa-relatorio.md) registra as quatro decisoes finais, escopo e limites. Os registros anteriores sao historicos. L07 exige autorizacao separada; sem push/deploy.

Data:18/12/2026. Complementa ADR0019, preserva P07. Autorização específica para L06-D/E e homologação; sem commit/push/deploy. A/B/C aceitos como base pelo diretor, sem descartar seu diff local.

## Decisões autorais

Ativação bônus com referência3000 substitui1200. Manutenção400/rodada adicional, primeira no fim da próxima rodada global como Hartowanie. Duração `min(2+rank,5)`; fim voluntário gratuito no próprio turno. Expert (rank4) ativa com uma reação antes do acerto, mesmo custo, sem bônus ou segunda defesa; erro não devolve recursos. Mestre (rank5) reconstrói funcionalidade de membros/órgãos legítimos temporariamente, sem custo extra, HP, anatomia adicional ou regeneração permanente. Não remover bloqueios neurológicos sobrenaturais, mentais ou da alma.

## Contrato técnico

`ManifestationTargeting.Trwanie` identifica o executor, sem inferir capacidade pelo nome. Definição verificada, acesso/conhecimento, pin no perfil e no escopo, política própria e maestria individual são obrigatórios. Não cadastrar conteúdo canônico automaticamente. Executor genérico de manifestações recusa pagamento/ativação de Trwanie; comando de Recursos arbitrado não pode encerrar uma instância paga ignorando seu ciclo.

Comandos de combate32/33/34: ativar convencional, encerrar voluntariamente e ativar Expert na janela atual. O servidor calcula tudo; payload extra, janela trocada, saldo insuficiente, limite, acesso e revisão inválidos recusam a unidade inteira. Expert persiste `Pending.TrwanieReactionUsed`, débito e reação antes de qualquer RNG. A janela original permanece; só prossegue sem outra defesa para esse ataque. Salvas/variantes conservam suas janelas e reservas de reações anteriores; oportunidades/contra-ataques sem janela não ganham nova reação silenciosamente.

`Participant.Trwanie` fixa definição/políticas/rank, início, duração, próximo débito e ID da ativação. O ID da confirmação identifica a liquidação, inclusive em ativações diferentes na mesma rodada. `HealthState.Trwanie.MasteryRank` só é preenchido após vínculo e pagamento legítimos. Leitura/prévia/reconexão não ativam, cobram ou encerram.

## Relógio e ausência de cobrança na expiração

O relógio de combate existente mantém os turnos da mesma rodada no mesmo instante e avança10s na fronteira global; não há avanço nos turnos extras. Para ativação na rodadaR, instanteT, duraçãoN:

- Expiração ao concluir R+N−1, em T+10N.
- Primeira manutenção ao concluir R+1, em T+20, como Hartowanie.
- Só pagar se essa fronteira preceder a expiração. A expiração liquida e não cobra manutenção.

| Rank | N | Expiração relativa | Manutenções relativas |
| --- | --- | --- | --- |
| 0 | 2 | +20s | nenhuma antes de expirar |
| 1 | 3 | +30s | +20s |
| 2 | 4 | +40s | +20s,+30s |
| 3–5 | 5 | +50s | +20s,+30s,+40s |

Essa tabela explicita a composição das três decisões confirmadas com o relógio atual; não cria uma cobrança no fim que não acrescente tempo. Perda comprovada de acesso encerra antes de nova cobrança. Prioridade Hartowanie/Trwanie com saldo insuficiente foi decidida pelo diretor: escolha do controlador. Até o executor QA2b, a colisão continua recusada antes de avançar o relógio, preservando o estado. Outras colisões permanecem pendentes. O gatilho global recebe a mesma fronteira retomável da mesa; pausa temporal não repete débito.

Decisão posterior L06-QA: fim de encontro sempre liquida Trwanie. Revisões antigas `duration.termination="manual"` continuam legíveis, mas não impedem o encerramento. O registro arbitrado explícito também liquida; Frozen legado sem evidência de Trwanie não é inferido. Incapacidade de liquidar (p.ex. P07 sem origem comprovável) recusa atomicamente o comando que o exigiria.

## Anatomia e consumidores

Sobreposição funcional via `TrwanieRules.Effective`; dados brutos permanecem imutáveis. Comprometido/incapacitado básico difere de região destruída/ausente severidade3 com `TemporaryReconstruction=true` no Mestre. Não criar região ausente do registro legítimo; não copiar equipamento. Região/lesão neurológica permanece sem supressão.

Ataque com `RequiredRegions`, proteção de regiões e cálculo de penalidades usam participante efetivo. Movimento/arena e manobras usam esse mesmo caminho de condições físicas, sem grants adicionais. Inventário controla peso, mãos e slots no modelo existente, sem nova fórmula anatômica por membro; reconstrução não modifica itens, quantidade, mãos exigidas ou equipamento equipado. Não introduzir penalidades novas por perna/braço ausente onde o motor anterior não as modela. Órgãos específicos e anatomias extraordinárias precisam de contrato antes de acrescentar comportamento.

## Projeções e limites

Mestre e controlador de pin conhecido recebem disponibilidade, custo contextual, rank, duração, manutenção e sobreposição funcional. Dano acumulado continua reservado ao mestre, como A/B/C; não criar política nova de informação. Catálogo, perfil, projeção de combate, hub, exportação e revisões usam o vínculo autorizado. O teste Chromium encontrou ausência inicial do filtro da definição no catálogo geral; filtro equivalente ao de Hartowanie/Strahl foi acrescentado, sem relaxar autorização. Maestrias importadas são públicas por contrato anterior; fixture usa nome genérico para não confundir publicação intencional com vazamento do vínculo.

Decisões posteriores L06-QA: na insuficiência para manutenções Hartowanie/Trwanie simultâneas, o controlador escolhe (executor QA2b.2, ver docs/l06-qa2b2.md); Expert não ativa contra oportunidade ou contra-ataque; membro reconstruído é indestrutível enquanto ativo, dano continua diferido. Permanecem sem contrato outras colisões, órgãos especiais e distinções neurológicas não tipadas. Permanecem fora: L07/L08+, Doskonałość, composição de talentos, custos excepcionais, analytics/rateio, novas reduções cumulativas e redutores de HP máximo independentes de CON sem adaptador.

Execução e rastreabilidade: [relatório L06](../l06-trwanie-relatorio.md). Parar para QA do Leonardo e aceite do diretor.
