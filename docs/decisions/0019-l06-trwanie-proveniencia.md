# ADR 0019 — Trwanie: congelamento, liquidação e proveniência de P07

Data: 18/12/2026. Candidato L06, sem aceite de QA, commit ou publicação.

## Contrato autoral

O pacote L06 autoriza o núcleo de Trwanie: HP absoluto congelado, máximo variável sem clamp do atual, danos individuais já mitigados, cura descartada, supressão física compatível sem curar lesão, bloqueios neurológicos preservados e encerramento com um único impacto de HP/sobrevivência. R005, R007, R024 e D07 são os casos centrais. Não há segunda mitigação, limiar ou corrosão no encerramento. Impactos, componentes, fontes, tempo e consequências anatômicas permanecem individuais.

Duas decisões explícitas posteriores do diretor encerram P07:

1. 600/1000 → Trwanie → maldição de −600 no máximo (600/400) → dano diferido200 → encerramento400/600 → cura500 resulta600/600. A elevação do máximo persiste após dano, cura, rodadas e reconexão.
2. Remover completamente a maldição restaura o máximo normal, com os outros modificadores legítimos: 600→1000, nunca1200. Guardar a proveniência da redução e de sua parcela neutralizada; impedir restauração duplicada, acumulação e reaplicação explorável.

Essas decisões não arbitram novas reduções cumulativas ou prioridades simultâneas sem regra. P07 está resolvida; Q08-12/15 permanecem apenas nesse resíduo específico.

## Representação e persistência

- `HealthState.Trwanie` guarda HP congelado, início conhecido, fonte arbitrada, fontes de CON na entrada e impactos. Registros legados `Frozen` com HP positivo aceitam fila sem inventar instante de ativação; fonte ambígua no encerramento exige arbitragem.
- `TrwanieSettlement` conserva a fila individual e o total/aplicado/overkill, máximo reconciliado, ledger anterior e eventual atribuição pendente. A fila ativa é consumida atomicamente uma única vez.
- `MaximumNeutralization` vincula somente a parcela necessária à fonte concreta (modificador, escrita de CON ou alteração base com anterior conhecido). A contribuição ao máximo existe enquanto a mesma fonte permanece ativa e o vínculo não está encerrado. Não altera CON e não é um bônus livre de HP.
- Remoção completa da origem marca o vínculo como `Released`. O máximo volta à fórmula com os outros modificadores; a reaplicação da mesma escrita não revive o vínculo antigo. IDs de modificadores já utilizados não podem ser reutilizados pelo contrato anterior.
- Se a remoção reabrir déficit anterior, a diferença ainda sem atribuição é reservada em `UnattributedDeficit`, uma única vez. Não recria parcelas consumidas nem escolhe origem/proporção de ferimentos antigos. O recibo conserva o ledger anterior para a decisão explícita do mestre; isso não é cura ou crédito livre.
- Alteração de CON/nível enquanto o vínculo está ativo, além da remoção completa comprovada, é conservadoramente recusada com erro específico. É limitação técnica deste recorte, não proibição autoral universal. Interações adicionais precisam de contrato antes de ampliar esse gate.
- Campos opcionais em snapshots JSON existentes; sem migração SQL ou dependência nova. Transação, revisão, receipt, outbox e projeção seguem o caminho comum.

## Integração e limites

Entrada/saída são comandos de Recursos exclusivos do mestre, com motivo e prévia/confirmação. Registram uma decisão já arbitrada; não concedem capacidade racial, não fixam custo, ação, duração ou maestria. Janelas/reação/trajetória/descanso/resolução temporal pendentes impedem a transição ambígua. Caster Strahl continua bloqueado, inclusive com saldo integral; receber Strahl é permitido e diferido.

A supressão usa natureza física explícita. Dados antigos sem classificação não são reinterpretados; condições mentais, espirituais, neurológicas, agarramento e obstáculos externos permanecem. Anatomia física comprometida/incapacitada pode funcionar temporariamente; membro destruído e reconstrução de Mestre não são implementados. Os registros brutos e seus relógios continuam existentes. Hartowanie é calculado antes da fila e sua manutenção continua no relógio global. Cura e recuperação de HP por Eco durante o congelamento não ficam guardadas; demais benefícios já implementados do Eco continuam.

Quando o agregado ultrapassa o HP, a perda e sobrevivência são resolvidas uma vez. O motor conserva componentes e overkill, mas não inventa um rateio entre fontes: o déficit é reservado com `RequiresArbitration`, como no contrato P06/Fase11. Mesmo sem overkill, redução do máximo pode exigir reconciliação explícita do ledger anterior. Não automatizar regeneração racial, exposição solar, corrosão, Doskonałość, reconstrução anatômica ou novas colisões de agenda neste pacote.

Testes e execução: [relatório L06](../l06-trwanie-relatorio.md).
