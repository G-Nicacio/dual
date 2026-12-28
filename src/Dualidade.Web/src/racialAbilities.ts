import type { RacialIdentity } from './mesa.ts';

// A mesma ordem do servidor. Natureza: 1 demoníaca, 2 divina.
const table: [string, 1 | 2, boolean][] = [['Strahl', 1, false], ['Regeneração', 1, true], ['Instinto', 1, true], ['Blutspur', 1, false], ['Höllenschrei', 1, false],
  ['Zbrojownia', 2, false], ['Voo', 2, true], ['Doskonałość', 2, false], ['Hartowanie', 2, false], ['Trwanie', 2, false], ['Cisza', 2, false], ['Przeskok', 2, false],
  ['Kotwica', 2, false], ['Bastion', 2, false], ['Klatka', 2, false], ['Odbicie', 2, false], ['Rozbicie', 2, false]];
export const racialAbilities = table.map(([name, nature, intrinsic], id) => ({ id, name, nature, intrinsic }));
// Zbrojownia treina a arma que materializa; Instinto e Voo não têm família própria.
const families = ['strahl', 'regeneration', '', 'blutspur', 'hollenschrei', '', '', 'doskonalosc', 'hartowanie', 'trwanie', 'cisza', 'przeskok', 'kotwica', 'bastion', 'klatka', 'odbicie', 'rozbicie'];
export const racialFamilies = racialAbilities.flatMap(item => families[item.id] ? [{ ...item, mastery: `racial-${families[item.id]}` }] : []);
export const racialMasteries: Record<string, string> = Object.fromEntries(racialFamilies.map(item => [item.mastery, item.name]));
export function racialNatureOf(identity: RacialIdentity | null | undefined): 1 | 2 | null {
  if (identity?.origin === 2) return 1;
  if (identity?.origin === 3) return 2;
  return (identity?.origin === 1 || identity?.origin === 4) && (identity.nature === 1 || identity.nature === 2) ? identity.nature : null;
}

type Revision = { id: string; version: string; verified: boolean; category: number; energyPolicyIds?: string[] | null; maintenancePolicyIds?: string[] | null;
  targeting?: { racial?: { kind: number } | null; regeneration?: boolean; hartowanie?: boolean; trwanie?: boolean; resolution?: number; attribute?: number | null; strahlSalvo?: number | null; strahlVariant?: number | null } };
type Pin = { id: string; version: string };
// Na ordem de RacialCapabilityKind do servidor, o número da capacidade nesta tabela.
const arsenal = [2, 6, 7, 3, 10, 11, 12, 5, 13, 14, 4, 15, 16];
const racialCategory = 2, strahlAttack = 1, will = 5;
export function racialAbilityOf(revision: Revision): number | null {
  const targeting = revision.targeting;
  if (!targeting || revision.category !== racialCategory) return null;
  if (targeting.racial) return arsenal[targeting.racial.kind] ?? null;
  return targeting.regeneration ? 1 : targeting.hartowanie ? 8 : targeting.trwanie ? 9
    : targeting.resolution === strahlAttack && targeting.attribute === will && targeting.strahlSalvo == null && targeting.strahlVariant == null ? 0 : null;
}
export type RacialProfile = { attacks: { id: string; name: string; source: string; version: string; attribute: number; dice: never[]; strahl: Pin; knownToController: boolean }[];
  regeneration?: Pin; hartowanie?: Pin; trwanie?: Pin; racialCapabilities?: Pin[]; anatomy?: { id: string; name: string; functional: boolean }[] };
// O que a ficha já pode levar para o encontro: capacidade conhecida, revisão verificada e todos os preços dela registrados neste personagem.
export function racialProfile(sheet: { masteries: { groupId: string; rank: number }[]; private: { racialIdentity?: RacialIdentity | null; racialKnowledge?: number[] | null } | null },
  policies: { id: string; manifestationId?: string | null }[], revisions: Revision[]): RacialProfile {
  const nature = racialNatureOf(sheet.private?.racialIdentity), found = new Map<number, Pin>();
  for (const revision of revisions) {
    const id = racialAbilityOf(revision), ability = id === null ? undefined : racialAbilities[id];
    if (!ability || !revision.verified || ability.nature !== nature) continue;
    const mastery = racialFamilies.find(item => item.id === id)?.mastery;
    if (!ability.intrinsic && !sheet.private?.racialKnowledge?.includes(ability.id) && !sheet.masteries.some(own => own.groupId === mastery && own.rank > 0)) continue;
    if ([...revision.energyPolicyIds ?? [], ...revision.maintenancePolicyIds ?? []].every(key => policies.some(policy => policy.id === key && policy.manifestationId === revision.id))) found.set(ability.id, { id: revision.id, version: revision.version });
  }
  const strahl = found.get(0), pins = [...found].filter(([id]) => arsenal.includes(id)).sort(([a], [b]) => a - b).map(([, pin]) => pin);
  return { attacks: strahl ? [{ id: 'strahl', name: 'Strahl', source: 'Revisão registrada na campanha', version: strahl.version, attribute: will, dice: [], strahl, knownToController: true }] : [],
    ...(found.has(1) ? { regeneration: found.get(1)! } : {}), ...(found.has(8) ? { hartowanie: found.get(8)! } : {}), ...(found.has(9) ? { trwanie: found.get(9)! } : {}),
    ...(pins.length ? { racialCapabilities: pins } : {}), ...(found.has(6) ? { anatomy: [{ id: 'wings', name: 'Asas', functional: true }] } : {}) };
}
