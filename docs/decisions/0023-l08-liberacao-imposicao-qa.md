# ADR 0023 — L08: origem, consentimento, ciclo e sigilo da tentativa

Status: aprovado para consolidação local pelo diretor na Operação L09, após conferência integral dos73 hashes do candidato homologado em1138 testes. Este ADR descreve o recorte L08; a autorização de implementação L09 é posterior e separada. Sem push/deploy.

## Contrato preservado

Relíquia, alma, técnica, portador, vínculo, conhecimento, prova de uso, consentimento e maestria têm identidades distintas. Um vínculo ativo por Relíquia e por portador. Revelação e prova pertencem ao vínculo; maestria individual legítima não é apagada por perda de acesso. Retirar consentimento preserva a Liberação já ativa, mas impede a próxima abertura. Não converter conhecimento sem uso em prova irrevogável.

Liberação e Imposição compartilham Manifestation, revisões fixadas, pagamento e instâncias; conservam contratos distintos. Ambas abrem com movimento. Só a Imposição inata possui contador, risco cerebral e cooldown. Encerramento voluntário de Liberação é gratuito, no próprio turno em combate e em fronteira segura fora dele. Nenhum reembolso ou limite universal de duração foi criado.

Recuperação cerebral é a modalidade deliberada bônus de Mestre em Regeneração Demoníaca: 20% de Eref antes de Controle/sobrecarga, pagamento integral mesmo sem lesão, sem HP obrigatório. Remove exclusivamente a lesão identificada da Imposição e seu cooldown; preserva tentativas e última tentativa. Descanso longo reseta tentativas sem curar lesão.

## Decisões de engenharia da auditoria

1. **Prévia não sorteia.** `ImpositionRules.Preview` valida origem, ação, custo, revisão, ciclo e a possibilidade conhecida de terminar o turno; devolve somente o candidato de pagamento/movimento. Não cria abertura, lesão, nova tentativa ou cursor futuro. Confirmação revalida e usa exclusivamente o RNG do encontro. Colisão periódica de regeneração ainda não arbitrada é recusada antes da rolagem, independentemente do resultado futuro.
2. **Controle direto restrito.** O controlador pode tentar a própria Imposição conhecida, self, sem efeitos ou manutenção, com políticas de pagamento conhecidas. O servidor resolve escopo/alvo, exige origem inata própria e oculta motivos reservados. Outras modalidades permanecem na arbitragem do mestre ou indisponíveis se faltarem contrato/adaptador.
3. **Manutenções conjuntas explícitas.** Uma raiz de Liberação sem efeitos temporizados pode fixar várias políticas próprias de categoria Relic em uma única cadência declarada. Uma cobrança atômica simultânea usa as revisões fixadas; insuficiência encerra sem débito parcial. Não foram criadas cadências independentes ou prioridades entre capacidades distintas. A agenda existente continua responsável por pausa, expiração e retomada.
4. **Incompatibilidade declarativa.** `Relic.ReleaseConstraint` opcional contém `GroupId` e fonte. Duas Liberações do mesmo grupo não coexistem; validação também cobre rotas legadas. Somente o mestre configura. Não há associação por nome, UUID canônico inventado ou grupo preenchido para Thalya/Cronos. O cadastro factual dessas identidades permanece necessário.
5. **Correções com barreira de acesso e cérebro.** Restauração genérica de checkpoint é recusada se reverter o estado de Imposição ou alterar vínculos, conhecimento/provas, consentimento, titularidade, selos de técnica, disponibilidade da Relíquia ou incompatibilidade. Evita zerar tentativas e recuperar acesso revogado. Snapshot idêntico e correções de outros estados continuam possíveis. Eventos, recibos e permissões atuais não são apagados. Uma correção que atravesse essas barreiras exige futuro fluxo específico e auditado; não se propõe contornar a barreira por edição de banco.

## Compatibilidade e limites

Novos campos opcionais são omitidos no JSON quando nulos. Não há migração nem alteração de dependências. As tabelas JSONB persistem grupos e estado cerebral pelo fluxo transacional existente. Não se reprocessam históricos para inventar provas, vínculos ou cânone.

Efeitos complexos na raiz temporizada, relógios não adaptados, custos não representados por políticas de Energy própria e colisões sem prioridade autoral continuam recusados explicitamente. O editor genérico de Relíquia continua administrativo: distinguir reparação, correção de dado incorreto e morte verdadeira por um estado próprio é trabalho técnico pendente; não há executor de reparação ou ressurreição da alma.

Testes, evidências, inventário e perguntas restantes: [relatório L08](../l08-qa-relatorio.md). Nenhum aceite de implementação futura decorre deste ADR.
