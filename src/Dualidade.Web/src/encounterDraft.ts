import type { Item, Model } from './assets.ts';

type Pin = { id: string; version: string };
export type Dice = { count?: number; sides?: number };
export type DraftAttack = { id: string; name: string; source?: string; version?: string; attribute: number; dice?: Dice[]; fixedDamage?: { type: number; amount?: number }[]; weaponId?: string; gearId?: string;
  masteryId?: string; ammunitionItemId?: string; reachMetres?: number; melee?: boolean; cost?: number; type?: number; form?: number; twoHanded?: boolean; energyPolicyIds?: string[]; knownToController?: boolean; strahl?: Pin };
// Só os campos que o formulário mexe. O que vier a mais pelo modo avançado continua no objeto.
export type DraftProfile = { characterId: string; position?: { x?: number; y?: number; z?: number }; source?: string; manualGeometryApproved?: boolean; attacks?: DraftAttack[]; team?: string; armor?: number; armorId?: string; shieldId?: string;
  counterAttackId?: string; initiativeSkill?: string; pendingAllocationApproval?: string; reactionCapacity?: number; throwRangeMetres?: number; defenseBonus?: number; blockBonus?: number; parryBonus?: number };
type Gear = { items: Item[]; models: Model[] };

export const attributeNames = ['Força', 'Velocidade', 'Constituição', 'Precisão', 'Inteligência', 'Vontade'];
export const damageNames = ['Físico', 'Solar', 'Maldito', 'Radiante', 'Primordial', 'Outro'];
export const formNames = ['Cortante', 'Perfurante', 'Contundente', 'Projétil'];
export const costNames = ['Ação principal', 'Ação bônus', 'Ação livre'];
export const armorNames = ['Nenhuma', 'Leve', 'Média', 'Pesada'];
export const kinds = { weapon: 0, shield: 1, armor: 2, ammunition: 4 };
const ranged = ['bows', 'crossbows', 'firearms'];
const stored = ['mochila', 'chão', 'ground'];

export const modelOf = (gear: Gear, item?: Item) => gear.models.find(model => model.id === item?.modelId && model.version === item.modelVersion);
export const itemOf = (gear: Gear, id?: string) => gear.items.find(item => item.id === id);
// As mesmas exigências do servidor para usar uma peça na luta: uma cópia inteira, em uso e de modelo verificado.
export const inHand = (gear: Gear, owner: string, kind: number) => gear.items.filter(item => item.ownerCharacterId === owner && item.quantity === 1 && !item.destroyed && !item.needsSeparation && item.exactIntegrity !== 0
  && !stored.includes(item.position) && modelOf(gear, item)?.verified && modelOf(gear, item)?.kind === kind);
export const weaponsOf = (gear: Gear, owner: string) => inHand(gear, owner, kinds.weapon).filter(item => modelOf(gear, item)?.weapon);
export const strikingGear = (gear: Gear, owner: string) => inHand(gear, owner, kinds.weapon).filter(item => modelOf(gear, item)?.mechanics?.unarmed);
export const needsAmmunition = (model?: Model) => Boolean(model?.weapon && ranged.includes(model.weapon.family) || model?.mechanics?.ammunitionType);
export const loadsItself = (model?: Model) => (model?.mechanics?.magazine ?? 0) > 0;
export function ammunitionFor(gear: Gear, owner: string, weapon?: Model) {
  const type = weapon?.mechanics?.ammunitionType;
  return loadsItself(weapon) ? [] : gear.items.filter(item => {
    const model = modelOf(gear, item);
    return item.ownerCharacterId === owner && item.quantity > 0 && !item.destroyed && model?.verified && model.kind === kinds.ammunition && (!type || model.mechanics?.ammunitionType === type);
  });
}
export const armorClass = (model?: Model) => ({ light: 1, medium: 2, heavy: 3 } as Record<string, number>)[model?.defense?.category ?? ''];

export const newId = (used: string[], base: string) => { let n = 1; while (used.includes(`${base}-${n}`)) n++; return `${base}-${n}`; };
export function weaponAttack(gear: Gear, owner: string, item: Item, id: string): DraftAttack {
  const model = modelOf(gear, item)!, stack = needsAmmunition(model) && !loadsItself(model) && !item.ammunition ? ammunitionFor(gear, owner, model)[0] : undefined;
  return { id, name: item.name, attribute: model.weapon!.allowedAttributes[0], dice: [], weaponId: item.id, knownToController: true, ...(stack ? { ammunitionItemId: stack.id } : {}), ...(ranged.includes(model.weapon!.family) ? { melee: false } : {}) };
}
// Não há dado padrão para golpe sem arma: o mestre preenche o dano.
export const freeAttack = (id: string): DraftAttack => ({ id, name: 'Golpe sem arma', attribute: 0, dice: [{}], reachMetres: 2, melee: true, masteryId: 'martial-arts', knownToController: true });
export function newProfile(characterId: string, others: DraftProfile[], prepared: { attacks: DraftAttack[] }, gear: Gear): DraftProfile {
  const used = prepared.attacks.map(attack => attack.id), taken = others.map(other => other.position?.x ?? 0);
  const armor = inHand(gear, characterId, kinds.armor)[0], shield = inHand(gear, characterId, kinds.shield)[0];
  return { characterId, position: { x: taken.length ? Math.max(...taken) + 2 : 0, y: 0, z: 0 }, source: '', manualGeometryApproved: false, ...prepared,
    ...(armor ? wear(gear, armor.id) : {}), ...(shield ? { shieldId: shield.id } : {}),
    attacks: [...prepared.attacks, ...weaponsOf(gear, characterId).map(item => { const id = newId(used, 'ataque'); used.push(id); return weaponAttack(gear, characterId, item, id); })] };
}
export function wear(gear: Gear, armorId: string | undefined): Pick<DraftProfile, 'armor' | 'armorId'> {
  return armorId ? { armorId, armor: armorClass(modelOf(gear, itemOf(gear, armorId))) ?? 0 } : { armorId: undefined, armor: undefined };
}

export function readProfiles(text: string): DraftProfile[] | null {
  try {
    const value = JSON.parse(text) as unknown;
    return Array.isArray(value) && value.every(item => item && typeof item === 'object' && (!('attacks' in item) || Array.isArray(item.attacks) && item.attacks.every((attack: unknown) => attack && typeof attack === 'object'))) ? value as DraftProfile[] : null;
  } catch { return null; }
}
const dealsDamage = (attack: DraftAttack) => Boolean(attack.weaponId || attack.strahl || attack.dice?.length || attack.fixedDamage?.length);
const wholeDice = (attack: DraftAttack) => (attack.dice ?? []).every(die => Number.isInteger(die.count) && die.count! > 0 && Number.isInteger(die.sides) && die.sides! > 0);
// Só o que o servidor recusaria com certeza, dito com o nome de quem precisa de ajuste.
export function encounterProblem(profiles: DraftProfile[], name: (id: string) => string, pending: (id: string) => boolean): string | null {
  if (profiles.length < 2) return 'Marque pelo menos dois participantes.';
  for (const profile of profiles) {
    const who = name(profile.characterId);
    if (!profile.attacks?.length) return `${who} está sem ataque. Adicione pelo menos um.`;
    const broken = profile.attacks.find(attack => !attack.strahl && (!attack.name?.trim() || !dealsDamage(attack) || !attack.weaponId && !wholeDice(attack)));
    if (broken) return `Complete o ataque ${broken.name ? `“${broken.name}” ` : ''}de ${who}: nome e dano.`;
    if (pending(profile.characterId) && !profile.pendingAllocationApproval?.trim()) return `${who} ainda tem pontos para distribuir. Termine a ficha ou escreva por que pode lutar assim.`;
    if (profile.shieldId && profile.attacks.some(attack => attack.twoHanded)) return `${who} não pode usar arma com as duas mãos e escudo ao mesmo tempo.`;
  }
  return profiles.every(profile => profile.manualGeometryApproved) ? null : 'Confira as posições e marque que elas estão certas.';
}
// Fonte em branco recebe a justificativa do mestre, escrita uma vez só no fim do formulário.
export const finishProfiles = (profiles: DraftProfile[], reason: string) => profiles.map(profile => ({ ...profile, source: profile.source?.trim() || reason,
  attacks: profile.attacks?.map(attack => ({ ...attack, source: attack.source?.trim() || reason, version: attack.version?.trim() || '1' })) }));
