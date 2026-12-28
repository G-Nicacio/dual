import type { ReactNode } from 'react';
import { Check, Choice, NumberField, TextField } from './Fields';
import { ammunitionFor, armorClass, armorNames, attributeNames, costNames, damageNames, formNames, freeAttack, inHand, itemOf, kinds, loadsItself, modelOf, needsAmmunition, newId, newProfile, strikingGear, weaponAttack, weaponsOf, wear,
  type DraftAttack, type DraftProfile } from './encounterDraft';
import type { Mesa } from './mesa';
import { racialProfile } from './racialAbilities';

type Character = Mesa['characters'][number];
const strahlCategory = 2;
export const preparedFor = (mesa: Mesa, character: Character) => racialProfile(character.sheet!, character.sheet!.resources?.private?.policies ?? [], mesa.assets?.private?.catalog?.manifestations ?? []);
const options = (names: string[]): [number, string][] => names.map((name, id) => [id, name]);

function AttackFields({ mesa, character, attack, set, remove }: { mesa: Mesa; character: Character; attack: DraftAttack; set: (attack: DraftAttack) => void; remove: () => void }) {
  const gear = { items: mesa.assets?.items ?? [], models: mesa.assets?.models ?? [] };
  const change = (part: Partial<DraftAttack>) => set({ ...attack, ...part });
  const discard = <button type="button" onClick={remove}>Tirar {attack.name || 'ataque'}</button>;
  if (attack.strahl) return <fieldset><legend>{attack.name}</legend><p>Já vem pronto da ficha.</p>{discard}</fieldset>;
  const weapon = modelOf(gear, itemOf(gear, attack.weaponId)), stacks = ammunitionFor(gear, character.id, weapon), gloves = strikingGear(gear, character.id);
  const attributes = weapon?.weapon?.allowedAttributes ?? attributeNames.map((_, id) => id), forms = weapon?.mechanics?.forms ?? [];
  const policies = (character.sheet?.resources?.private?.policies ?? []).filter(policy => !policy.maintenance && policy.category !== strahlCategory);
  const simple = (attack.dice?.length ?? 0) <= 1 && (attack.fixedDamage?.length ?? 0) <= 1, die = attack.dice?.[0], flat = attack.fixedDamage?.[0];
  const roll = (part: { count?: number; sides?: number }) => { const next = { ...die, ...part }; change({ dice: next.count === undefined && next.sides === undefined ? [] : [next] }); };
  return <fieldset><legend>{attack.name || 'Ataque sem nome'}</legend>
    <TextField label="Nome do ataque" value={attack.name} set={name => change({ name })} required />
    <Choice label="Atributo do ataque" value={attack.attribute} set={value => change({ attribute: Number(value) })} options={attributes.map(id => [id, attributeNames[id]])} />
    <Choice label="Gasta" value={attack.cost ?? 0} set={value => change({ cost: Number(value) })} options={options(costNames)} />
    {attack.weaponId ? <>
      {forms.length > 1 && <Choice label="Jeito de bater" value={attack.form ?? forms[0]} set={value => change({ form: Number(value) })} options={forms.map(id => [id, formNames[id]])} />}
      {needsAmmunition(weapon) && <Choice label="Munição" value={attack.ammunitionItemId} set={value => change({ ammunitionItemId: value || undefined })} options={[['', `Carregada na arma (${itemOf(gear, attack.weaponId)?.ammunition ?? 0})`], ...stacks.map((item): [string, string] => [item.id, `${item.name} (${item.quantity})`])]} />}
      {weapon?.mechanics?.twoHandedDice && <Check label="Usar com as duas mãos" value={attack.twoHanded} set={value => change({ twoHanded: value || undefined })} />}
      <p className="muted">{loadsItself(weapon) ? 'Dano, alcance e carregador vêm da arma.' : 'Dano e alcance vêm da arma.'}</p>
    </> : <>
      {simple ? <><NumberField label="Quantidade de dados" min={1} step={1} value={die?.count} set={count => roll({ count })} /><NumberField label="Lados do dado" min={1} step={1} value={die?.sides} set={sides => roll({ sides })} />
        <NumberField label="Dano fixo" min={0} value={flat?.amount} set={amount => change({ fixedDamage: amount === undefined ? undefined : [{ type: attack.type ?? 0, amount }] })} />
        <Choice label="Dano do tipo" value={attack.type ?? flat?.type ?? 0} set={value => change({ type: Number(value), ...(flat ? { fixedDamage: [{ ...flat, type: Number(value) }] } : {}) })} options={options(damageNames)} /></>
        : <p className="muted">Este ataque tem mais de uma parcela de dano. Mexa nele no modo avançado.</p>}
      <Choice label="Jeito de bater" value={attack.form} set={value => change({ form: value === '' ? undefined : Number(value) })} options={[['', 'Não informado'], ...options(formNames)]} />
      <NumberField label="Alcance (m)" min={0} value={attack.reachMetres ?? 2} set={reachMetres => change({ reachMetres })} />
      <Choice label="Maestria usada" value={attack.masteryId} set={value => change({ masteryId: value || undefined, ...(value === 'martial-arts' ? {} : { gearId: undefined }) })} options={[['', 'Nenhuma'], ...mesa.masteryCatalog.map((mastery): [string, string] => [mastery.id, mastery.name])]} />
      {gloves.length > 0 && attack.masteryId === 'martial-arts' && <Choice label="Peça que reforça o golpe" value={attack.gearId} set={value => change({ gearId: value || undefined })} options={[['', 'Nenhuma'], ...gloves.map((item): [string, string] => [item.id, item.name])]} />}
      <Check label="É corpo a corpo" value={attack.melee ?? true} set={melee => change({ melee })} />
    </>}
    {policies.map(policy => <Check key={policy.id} label={`Cobrar Energy: ${policy.name}`} value={attack.energyPolicyIds?.includes(policy.id)} set={value => { const kept = (attack.energyPolicyIds ?? []).filter(id => id !== policy.id); const next = value ? [...kept, policy.id] : kept; change({ energyPolicyIds: next.length ? next : undefined }); }} />)}
    <Check label="Quem controla a ficha vê este ataque" value={attack.knownToController} set={knownToController => change({ knownToController })} />
    {discard}
  </fieldset>;
}

function Fighter({ mesa, character, profile, set }: { mesa: Mesa; character: Character; profile: DraftProfile; set: (profile: DraftProfile) => void }) {
  const gear = { items: mesa.assets?.items ?? [], models: mesa.assets?.models ?? [] };
  const change = (part: Partial<DraftProfile>) => set({ ...profile, ...part });
  const attacks = profile.attacks ?? [], used = attacks.map(attack => attack.id), id = newId(used, 'ataque');
  const armors = inHand(gear, character.id, kinds.armor), shields = inHand(gear, character.id, kinds.shield), weapons = weaponsOf(gear, character.id);
  const place = (axis: 'x' | 'y' | 'z', label: string) => <NumberField label={label} required value={profile.position?.[axis] ?? 0} set={value => change({ position: { ...profile.position, [axis]: value } })} />;
  const replace = (index: number, attack: DraftAttack) => change({ attacks: attacks.map((old, i) => i === index ? attack : old) });
  const drop = (index: number) => change({ attacks: attacks.filter((_, i) => i !== index), ...(profile.counterAttackId === attacks[index].id ? { counterAttackId: undefined } : {}) });
  const extras: ReactNode = <details><summary>Mais opções de {character.name}</summary><div className="sheet-grid">
    <Choice label="Iniciativa com" value={profile.initiativeSkill ?? 'reflexes'} set={initiativeSkill => change({ initiativeSkill })} options={[['reflexes', 'Reflexos'], ['instinct', 'Instinto']]} />
    <NumberField label="Reações por rodada" min={0} step={1} value={profile.reactionCapacity ?? 1} set={reactionCapacity => change({ reactionCapacity })} />
    <NumberField label="Alcance de arremesso (m)" min={0} value={profile.throwRangeMetres} set={throwRangeMetres => change({ throwRangeMetres })} />
    <NumberField label="Bônus de defesa" value={profile.defenseBonus} set={defenseBonus => change({ defenseBonus })} />
    <NumberField label="Bônus de bloqueio" value={profile.blockBonus} set={blockBonus => change({ blockBonus })} />
    <NumberField label="Bônus de aparo" value={profile.parryBonus} set={parryBonus => change({ parryBonus })} />
  </div><p className="muted">O que a armadura, o escudo e a arma já dão entra sozinho. Preencha aqui só o que for a mais.</p></details>;
  return <fieldset className="fighter"><legend>{character.name}</legend>
    <TextField label="Time" value={profile.team} set={team => change({ team: team || undefined })} max={80} list="encounter-teams" placeholder="Sem time" />
    {place('x', 'Posição X (m)')}{place('y', 'Posição Y (m)')}{place('z', 'Altura do chão (m)')}
    {armors.length > 0 && <Choice label="Armadura" value={profile.armorId} set={value => change(wear(gear, value || undefined))} options={[['', 'Nenhuma'], ...armors.map((item): [string, string] => [item.id, item.name])]} />}
    {profile.armorId && armorClass(modelOf(gear, itemOf(gear, profile.armorId))) === undefined && <Choice label="Peso da armadura" value={profile.armor ?? 0} set={value => change({ armor: Number(value) })} options={options(armorNames)} />}
    {shields.length > 0 && <Choice label="Escudo" value={profile.shieldId} set={value => change({ shieldId: value || undefined })} options={[['', 'Nenhum'], ...shields.map((item): [string, string] => [item.id, item.name])]} />}
    {attacks.length > 0 && <Choice label="Golpe do Aparo" value={profile.counterAttackId} set={value => change({ counterAttackId: value || undefined })} options={[['', 'Não apara'], ...attacks.map((attack): [string, string] => [attack.id, attack.name || 'Ataque sem nome'])]} />}
    {!character.sheet!.canEnterEncounter && <TextField label="Por que luta com pontos sobrando" value={profile.pendingAllocationApproval} set={text => change({ pendingAllocationApproval: text || undefined })} max={1000} />}
    {attacks.map((attack, index) => <AttackFields key={attack.id ?? index} mesa={mesa} character={character} attack={attack} set={next => replace(index, next)} remove={() => drop(index)} />)}
    {attacks.length === 0 && <p>Nenhum ataque ainda. Arma só aparece aqui se estiver em uso, fora da mochila.</p>}
    <div className="actions">{weapons.map(item => <button type="button" key={item.id} onClick={() => change({ attacks: [...attacks, weaponAttack(gear, character.id, item, id)] })}>Atacar com {item.name}</button>)}
      <button type="button" onClick={() => change({ attacks: [...attacks, freeAttack(id)] })}>Adicionar golpe sem arma</button></div>
    {extras}
  </fieldset>;
}

export function EncounterForm({ mesa, profiles, set }: { mesa: Mesa; profiles: DraftProfile[]; set: (profiles: DraftProfile[]) => void }) {
  const gear = { items: mesa.assets?.items ?? [], models: mesa.assets?.models ?? [] };
  const ready = mesa.characters.filter(character => character.sheet?.resources), missing = mesa.characters.filter(character => !character.sheet?.resources);
  const teams = [...new Set(profiles.map(profile => profile.team).filter(Boolean))];
  return <><fieldset><legend>Quem participa</legend>
    {ready.map(character => <Check key={character.id} label={character.name} value={profiles.some(profile => profile.characterId === character.id)}
      set={value => set(value ? [...profiles, newProfile(character.id, profiles, preparedFor(mesa, character), gear)] : profiles.filter(profile => profile.characterId !== character.id))} />)}
    {ready.length < 2 && <p>É preciso ter pelo menos duas fichas com Energy e saúde iniciadas.</p>}
    {missing.length > 0 && <p className="muted">Fora da lista por falta de Energy e saúde na ficha: {missing.map(character => character.name).join(', ')}.</p>}
  </fieldset>
    <datalist id="encounter-teams">{teams.map(team => <option key={team} value={team} />)}</datalist>
    {profiles.map((profile, index) => { const character = ready.find(item => item.id === profile.characterId); return character && <Fighter key={profile.characterId} mesa={mesa} character={character} profile={profile} set={next => set(profiles.map((old, i) => i === index ? next : old))} />; })}
    {profiles.length > 0 && <Check label="Conferi as posições de todo mundo" value={profiles.every(profile => profile.manualGeometryApproved)} set={value => set(profiles.map(profile => ({ ...profile, manualGeometryApproved: value })))} />}
  </>;
}
