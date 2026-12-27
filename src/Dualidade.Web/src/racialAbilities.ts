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
