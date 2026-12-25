# MEGA2 — confirmação histórica de Imortalidade convencional N1–N6

Baseline ImmortalMaterialization: 2193 testes DEV, 298 caminhos. Fundamentação IM-01–04 e complementos A/B, sem novas regras de cânone.

- GM sob lock reafirma exatamente os planos históricos selecionados, por slot, com Inata narrativa individual e ImmortalCommand não vazio. Prepare não cria nem reserva ativos.
- Prepare recompõe receita, autoridade, quatro orçamentos e ficha. O registro de Imortalidade integral e a Inata narrativa estão nas linhas do selo. Confirm exige igualdade de ImmortalCommand e CommandId, recomputa o selo e preserva idempotência.
- Inata, alma, titularidade, ficha e recibo persistem na mesma transação usando o registro narrativo existente; não há definição ou executor de técnica. Auditoria ConfirmGeneration (privada ao mestre) vincula CharacterId, CandidateId e HistoricalImmortality (aquisição persistida) por índice da seleção ordenada.
- Consumo consultado sob lock: slots consumidos preservam somente linha e plano históricos, sem reconstrução/capture. Cópia de revisão de draft consumido e reconfirmação por novo comando rejeitadas. Revalidação e alteração apenas de review permitem confirmar os slots restantes. Não há Relíquia preexistente a ocupar/alterar neste adaptador; não introduzimos diagnóstico de falha de Relíquia para Imortais.
- Sem Vox inicial, Relíquia inicial, capacidades de Aceitação/Assimilação não vazias, Imortalidade Absoluta, estado residual, combinações ou N7–N10. Não executa pacto, perda de memória, regeneração, transe, morte, retorno ou alteração de idade pública.
- Mantemos o marcador de materialização no resultado de prévia para compatibilidade do replay; readiness não acrescenta mais o bloqueio específico de adaptador indisponível, mas continua parcial. O Prepare autoritativo é obrigatório. UI não modificada; seleção e confirmação são DTOs de servidor.

## QA

Cinco novas regressões PostgreSQL: humano N1 e N6, híbrido divino Desconhecimento e demoníaco Assimilação vazia N6; multisseleção A/C em ordem inversa seguida de B, titularidades, acessos exclusivos, auditoria individual, comando real, selo, replay concorrente e continuidade. A regressão anterior de draft privado agora exige rejeição por plano ausente (não mais adaptador indisponível), mantendo todas as garantias de ausência de writes. Os testes de produção C# dependem do DEV.
