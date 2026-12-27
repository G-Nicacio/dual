// Rituais: o sistema guarda conhecimento, contas e registro. A ordem das listas segue Domain/Rituals.cs.
export type RitualDefinition = { id: string; name: string; translation: string; description: string; preparationMinutes: number; executionMinutes: number; energy: number; essentials: string[]; auxiliaries: string[]; substitutes: string[]; source: string; limits: string; transferShare?: number };
export type RitualCasting = { id: string; ritualId: string; name: string; characterId: string; at: number; factor: number; status: number; preparationMinutes: number; executionMinutes: number; cost: number; paid: number; terms: RitualDefinition;
  swap?: { component: string; replacement: string; approved: boolean }; donorId?: string; receiverId?: string; transfer?: number; flaw?: string; outcome?: string };
export type Rituals = { definitions?: RitualDefinition[] | null; known?: { characterId: string; ritualId: string }[] | null; castings?: RitualCasting[] | null };
export const ritualCommand = 31;
export const ritualAct = { import: 0, teach: 1, forget: 2, propose: 3, review: 4, invest: 5, finish: 6, cancel: 7 } as const;
export const infernalFactors = ['Já está no Inferno', 'Ambiente infernal', 'Componente demoníaco', 'Energia demoníaca'];
export const ritualStatus = ['Esperando o mestre conferir', 'Pronto para executar', 'Concluído', 'Falhou', 'Cancelado'];
export const isOpen = (casting: RitualCasting) => casting.status < 2;
const number = (value: number) => value.toLocaleString('pt-BR');
export const ritualPrice = (r: { preparationMinutes: number; executionMinutes: number; cost: number }) => `${number(r.preparationMinutes)} min de preparo, ${number(r.executionMinutes)} min de execução, ${number(r.cost)} de Energy`;
// Energy sempre inteira. Vazio é diferente de zero: quem chama decide se pode faltar.
export function wholeEnergy(text: string): number | null {
  const typed = text.trim().replace(/\./g, '');
  return /^\d{1,10}$/.test(typed) && Number(typed) <= 1_000_000_000 ? Number(typed) : null;
}
export function castingText(c: RitualCasting, name: (id: string) => string): string[] {
  return [`${name(c.characterId)}: ${ritualPrice(c)}. Investido: ${number(c.paid)} de ${number(c.cost)}.`, `Fora do Inferno, conta com: ${infernalFactors[c.factor].toLowerCase()}.`,
    ...(c.transfer === undefined ? [] : [`${name(c.donorId ?? '')} entrega ${number(c.transfer)} de Energy a ${name(c.receiverId ?? '')}, que recebe ${number(Math.floor(c.transfer * (c.terms.transferShare ?? 0)))}.`]),
    ...(c.swap ? [`Troca ${c.swap.component} por ${c.swap.replacement} (${c.swap.approved ? 'aceita' : 'sem aval do mestre'}).`] : []),
    ...(c.flaw ? [`Erro no preparo: ${c.flaw}`] : []), ...(c.outcome ? [c.outcome] : [])];
}
