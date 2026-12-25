// Leitura do placar bruto que o servidor acumulou. Não pontua, não escolhe responsável e não calcula recompensa.
export type ScoreShare = { authorId?: string | null; effective: number; overkill?: number; originatorId?: string | null };
export type ScoreLine = { category: number; targetId: string; amount: number; authorId?: string | null; overkill?: number; originatorId?: string | null; stage?: number | null; detail?: string | null; againstId?: string | null; frozen?: boolean };
export type ScoreMilestone = { death: boolean; targetId: string; at: number; cause?: number | null; impact?: ScoreShare[] | null };
export type CombatScore = { lines: ScoreLine[]; milestones: ScoreMilestone[]; incomplete?: boolean };
type Named = (id: string) => string;

const Damage = 0, VitalCost = 1, Healing = 2, Prevention = 3;
const categoryNames = ['Dano', 'Custo vital', 'Cura', 'Prevenção', 'Retorno no teste de morte', 'Ajuste do mestre', 'Mudança de HP máximo', 'Ressurgimento', 'Mudança sem explicação'];
const stageNames = ['barreira', 'resistência', 'bloqueio', 'mitigação'];

export const amountText = (value: number) => value.toLocaleString('pt-BR', { maximumFractionDigits: 6 });
// Com registro incompleto, zero não foi observado: é desconhecido. O que foi contado é só um mínimo.
export const observed = (value: number, incomplete: boolean) =>
  !incomplete ? amountText(value) : value === 0 ? 'desconhecido' : `pelo menos ${amountText(value)}`;

export function scoreRows(score: CombatScore, participants: string[]) {
  const authors = score.lines.flatMap(l => l.authorId ? [l.authorId] : []);
  const sum = (lines: ScoreLine[], pick: (l: ScoreLine) => number) => lines.reduce((total, l) => total + pick(l), 0);
  const of = (category: number, keep: (l: ScoreLine) => boolean) => score.lines.filter(l => l.category === category && keep(l));
  return [...new Set([...participants, ...authors])].map(id => {
    const caused = of(Damage, l => l.authorId === id && l.targetId !== id);
    return {
      id, caused: sum(caused, l => l.amount), overkill: sum(caused, l => l.overkill ?? 0),
      received: sum(of(Damage, l => l.targetId === id), l => l.amount),
      healed: sum(of(Healing, l => l.authorId === id), l => l.amount), recovered: sum(of(Healing, l => l.targetId === id), l => l.amount),
      prevented: sum(of(Prevention, l => l.authorId === id), l => l.amount), vitalCost: sum(of(VitalCost, l => l.targetId === id), l => l.amount),
    };
  });
}

// Quantidade sem autor. Existe para não deixar a soma dos personagens parecer completa.
export function unattributed(score: CombatScore, category = Damage) {
  const lines = score.lines.filter(l => l.category === category && !l.authorId);
  return lines.length === 0 ? null : { amount: lines.reduce((n, l) => n + l.amount, 0), overkill: lines.reduce((n, l) => n + (l.overkill ?? 0), 0) };
}

const who = (id: string | null | undefined, name: Named) => id ? name(id) : 'autoria desconhecida';
export function shareText(share: ScoreShare, name: Named) {
  return `${who(share.authorId, name)} (efetivo ${amountText(share.effective)}, excesso ${amountText(share.overkill ?? 0)}${share.originatorId ? `, golpe original de ${name(share.originatorId)}` : ''})`;
}
export function milestoneText(m: ScoreMilestone, name: Named) {
  const impact = (m.impact ?? []).map(s => shareText(s, name)).join('; ');
  const cause = m.cause === 0 ? impact ? `dano de ${impact}` : 'dano de autoria desconhecida'
    : m.cause === 1 ? 'custo vital próprio' : m.cause === 3 ? 'falha no teste de morte, sem golpe associado'
      : m.cause === 4 ? 'decisão do mestre, sem golpe associado' : m.cause === 5 ? 'mudança de HP máximo, sem autoria' : 'causa e autoria desconhecidas';
  return `${m.death ? 'Morte' : 'Queda'} de ${name(m.targetId)} aos ${amountText(m.at)} s: ${cause}`;
}
export function lineText(l: ScoreLine, name: Named) {
  const label = categoryNames[l.category] ?? 'Registro desconhecido';
  if (l.category === Damage || l.category === Healing)
    return `${label} em ${name(l.targetId)}, por ${who(l.authorId, name)}: ${amountText(l.amount)}${l.overkill ? `, mais ${amountText(l.overkill)} de excesso` : ''}${l.originatorId ? `; golpe original de ${name(l.originatorId)}` : ''}`;
  if (l.category === VitalCost) return `${label} de ${name(l.targetId)}: ${amountText(l.amount)}${l.overkill ? `, mais ${amountText(l.overkill)} além do HP` : ''}`;
  if (l.category === Prevention)
    return `${label} em ${name(l.targetId)}, por ${who(l.authorId, name)}: ${amountText(l.amount)} na etapa de ${stageNames[l.stage ?? -1] ?? 'tipo desconhecido'}${l.detail ? ` (${l.detail})` : ''}, contra ${l.againstId ? name(l.againstId) : 'atacante desconhecido'}${l.originatorId ? `; golpe original de ${name(l.originatorId)}` : ''}${l.frozen ? '; durante Trwanie' : ''}`;
  // As demais linhas guardam HP antes menos depois. Para quem lê, o sinal é o do HP.
  return `${label} de ${name(l.targetId)}: ${l.amount > 0 ? '−' : '+'}${amountText(Math.abs(l.amount))} HP${l.detail ? ` (${l.detail})` : ''}`;
}
