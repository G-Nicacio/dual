import { chanceText, equipmentPositions, exactNumber } from './equipmentSets.ts';
import { talentModes, usesFactor, type TalentPreference } from './talentPreferences.ts';
import type { SummarySheet } from './SheetSummary';

// D09-137 na ficha integral: de onde veio cada talento, recurso e equipamento. O servidor refaz a preparação; aqui só se confere e se dá nome.
export type TalentFact = { id: string; name: string; present: boolean; origin: number; chance?: number; requiredBy: string[]; preference?: TalentPreference; suggested?: boolean };
export type HpFact = { fromLevel: number; constitution: number; fromConstitution: number; other: number; maximum: number; deficit: number; current: number };
export type EnergyFact = { stock: number; protected: number; reserve: number; deficit: number; current: number };
export type EquipmentFact = { placement: number; origin: number; modelId?: string; version?: string; chance?: number };
export type SpellFact = { id: string; version: string; name: string; origin: number; chance?: number };
export type VoxFact = { known: boolean; spells: SpellFact[]; percent?: number };
export type GrantFact = { kind: number; name: string; source?: string; attribute?: number; value?: number };
export type SheetFacts = { slot: number; summary: SummarySheet; talents: TalentFact[]; hp: HpFact; energy?: EnergyFact; equipment?: EquipmentFact[]; vox?: VoxFact; grants?: GrantFact[] };
export type SheetExplanation = { seal: string; candidates: SheetFacts[] };
type Piece = { modelId: string; version: string; placement: number; name: string };
export type ExplainedSheet = { slot: number; name: string; spent: SummarySheet['spent']; hp: number | null; energy: number | null; talents: { id: string }[]; equipment?: { items: Piece[] };
  vox?: { learned: { pin: { id: string; version: string } }[] }; initialInnate?: object; initialRelic?: object; initialProfane?: object; avatarAcquisition?: object; initialFirstEcho?: { relicPlan?: object | null }; immortality?: object;
  initialNaturals?: object[]; initialAcceptanceCapacities?: object[] };

export const sheetOrigins = [
  { title: 'Pedido do mestre', detail: 'você escolheu exatamente isto.' },
  { title: 'Sem alternativa', detail: 'com as suas escolhas e o que este candidato pode ter, não havia outro resultado.' },
  { title: 'Sorteado', detail: 'havia mais de um resultado possível. A chance é a que valia antes do sorteio.' },
];
const grantNames = ['Inata', 'Relíquia', 'Profano', 'Avatar', 'Primeiro Eco', 'Imortalidade', 'Atributo natural extraordinário', 'Capacidade de Aceitação'];
const attributeNames = ['FOR', 'VEL', 'CON', 'PRE', 'INT', 'VON'];
const close = (left: number, right: number) => Math.abs(left - right) <= 1e-6 * Math.max(1, Math.abs(right));
const isChance = (value: unknown) => typeof value === 'number' && value >= 0 && value <= 1;
const same = (left: string[], right: string[]) => JSON.stringify([...left].sort()) === JSON.stringify([...right].sort());
const piece = (item: { placement: number; modelId?: string; version?: string }) => JSON.stringify([item.placement, item.modelId, item.version]);

// Quantas concessões de cada tipo a ficha da tela tem, na ordem dos tipos do servidor.
const grantCounts = (sheet: ExplainedSheet) => [sheet.initialInnate ?? sheet.initialProfane, sheet.initialRelic ?? sheet.initialProfane ?? sheet.initialFirstEcho?.relicPlan, sheet.initialProfane, sheet.avatarAcquisition, sheet.initialFirstEcho, sheet.immortality]
  .map((item): number => item ? 1 : 0).concat(sheet.initialNaturals?.length ?? 0, sheet.initialAcceptanceCapacities?.length ?? 0);
const matchesVox = (vox: VoxFact | undefined, sheet: ExplainedSheet) => {
  const pin = (item: { id: string; version: string }) => JSON.stringify([item.id, item.version]);
  return vox === undefined ? !sheet.vox : vox.known === !!sheet.vox && same(vox.spells.map(pin), (sheet.vox?.learned ?? []).map(item => pin(item.pin)))
    && (vox.known || vox.percent !== undefined) && (vox.percent === undefined || vox.percent > 0 && vox.percent <= 100)
    && vox.spells.every(item => sheetOrigins[item.origin] !== undefined && (item.origin === 0 ? item.chance === undefined : item.origin === 1 && item.chance === undefined || isChance(item.chance) && item.chance! > 0 && (item.origin === 1) === (item.chance === 1)));
};

// A resposta só vale se falar exatamente destas fichas e as contas fecharem.
export function matchesSheetExplanation(answer: SheetExplanation, seal: string, sheets: ExplainedSheet[]): boolean {
  return answer.seal === seal && answer.candidates.length === sheets.length && sheets.every((sheet, index) => {
    const { slot, summary, talents, hp, energy, equipment, vox, grants } = answer.candidates[index], present = talents.filter(item => item.present);
    return slot === sheet.slot && summary.currentHp === sheet.hp && summary.currentEnergy === sheet.energy && summary.hpMaximum === hp.maximum
      && (['attributes', 'skills', 'masteries', 'talents'] as const).every(key => summary.spent[key] === sheet.spent[key])
      && same(present.map(item => item.id), sheet.talents.map(item => item.id)) && new Set(talents.map(item => item.id)).size === talents.length
      && talents.every(item => sheetOrigins[item.origin] !== undefined && (item.chance === undefined ? item.present !== (item.preference?.mode === 4) : isChance(item.chance) && (item.chance > 0 || !item.present) && (item.chance < 1 || item.present))
        && (!item.suggested || item.preference?.mode === 2) && item.requiredBy.every(id => present.some(other => other.id === id)))
      && hp.current === sheet.hp && close(hp.fromLevel + hp.fromConstitution + hp.other, hp.maximum) && close(hp.maximum - hp.deficit, hp.current)
      && (energy ? energy.current === sheet.energy && close(energy.reserve - energy.deficit, energy.current) : sheet.energy === null)
      && same((equipment ?? []).filter(item => item.modelId !== undefined).map(piece), (sheet.equipment?.items ?? []).map(piece))
      && (equipment ?? []).every(item => sheetOrigins[item.origin] !== undefined && equipmentPositions[item.placement] !== undefined && (item.origin === 0 ? item.chance === undefined : isChance(item.chance)))
      && matchesVox(vox, sheet) && (grants ?? []).every(item => grantNames[item.kind] !== undefined) && JSON.stringify(grantNames.map((_, kind) => (grants ?? []).filter(item => item.kind === kind).length)) === JSON.stringify(grantCounts(sheet));
  });
}

export function talentReason(fact: TalentFact, talents: TalentFact[]): string {
  const asked = fact.preference && fact.origin !== 0 ? ` ${fact.suggested ? 'Escolha inteligente' : 'Seu pedido'}: ${talentModes[fact.preference.mode].toLowerCase()}${usesFactor(fact.preference.mode) ? `, ${fact.preference.factor} vezes` : ''}.` : '';
  const base = fact.origin === 0 ? `${sheetOrigins[0].title}: ${talentModes[fact.preference!.mode].toLowerCase()}.`
    : fact.chance === undefined ? fact.origin === 1 ? 'Escolhido pela avaliação do catálogo inteiro para esta ficha.' : 'Sorteado entre todos os talentos possíveis do catálogo.'
    : fact.origin === 1 ? `${sheetOrigins[1].title}.` : `${sheetOrigins[2].title}, com chance de ${chanceText(fact.chance)}.`;
  const needed = fact.requiredBy.length ? ` Pré-requisito de ${fact.requiredBy.map(id => talents.find(item => item.id === id)!.name).join(', ')}, que também ${fact.requiredBy.length > 1 ? 'estão' : 'está'} na ficha.` : '';
  return base + asked + needed;
}
export function hpReason(hp: HpFact): string {
  return `${exactNumber(hp.fromLevel)} do nível + ${exactNumber(hp.fromConstitution)} da CON (3 vezes ${exactNumber(hp.constitution)})${hp.other ? ` + ${exactNumber(hp.other)} de outras regras` : ''} = máximo de ${exactNumber(hp.maximum)}`
    + (hp.deficit ? `, menos ${exactNumber(hp.deficit)} do déficit inicial = ${exactNumber(hp.current)}.` : '. Começa cheio.');
}
export function energyReason(energy: EnergyFact): string {
  return `Do estoque verdadeiro de ${exactNumber(energy.stock)}, ${exactNumber(energy.protected)} são protegidos e o personagem acessa ${exactNumber(energy.reserve)}, conforme nível, Manipulação e VON`
    + (energy.deficit ? `, menos ${exactNumber(energy.deficit)} do déficit inicial = ${exactNumber(energy.current)}.` : '. Começa com tudo o que acessa.');
}
export function equipmentReason(fact: EquipmentFact, pieces: Piece[]): string {
  const name = fact.modelId === undefined ? 'nada' : pieces.find(item => piece(item) === piece(fact))!.name;
  const why = fact.origin === 2 && fact.placement === 0 ? `peça ocasional, com chance de ${chanceText(fact.chance!)}` : fact.origin === 2 ? `${sheetOrigins[2].title.toLowerCase()} entre as alternativas indicadas, com chance de ${chanceText(fact.chance!)}` : sheetOrigins[fact.origin].title.toLowerCase();
  return `${equipmentPositions[fact.placement]}: ${name}, ${why}.`;
}
export function voxReason(vox: VoxFact): string {
  const drawn = vox.percent === undefined ? '' : ` O conhecimento inteiro era ocasional, com chance de ${chanceText(vox.percent / 100)}`;
  if (!vox.known) return `Nenhum.${drawn}, e não saiu para este candidato.`;
  return (vox.spells.length ? '' : 'Nenhum dos indicados cabia nesta ficha.') + (drawn && `${drawn}, e saiu para este candidato.`);
}
export function spellReason(spell: SpellFact): string {
  return `${spell.name}: ${spell.origin === 2 ? `sorteado entre os Vox indicados que esta ficha poderia aprender, com chance de ${chanceText(spell.chance!)}` : spell.origin === 1 && spell.chance === undefined ? 'escolhido pela função, entre os indicados que esta ficha poderia aprender' : sheetOrigins[spell.origin].title.toLowerCase()}.`;
}
export function grantReason(grant: GrantFact): string {
  const what = grant.attribute === undefined ? grant.name : `${attributeNames[grant.attribute]} ${grant.value}`;
  return `${grantNames[grant.kind]}: ${what}, pedido do mestre${grant.source ? ` (fonte: ${grant.source})` : ''}.`;
}
