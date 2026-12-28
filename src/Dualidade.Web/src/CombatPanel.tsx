import { CyberActions, ResponseChoice, StrikeChoice, strikeOf } from './CyberCombat';
import { EncounterForm, preparedFor } from './EncounterForm';
import { encounterProblem, finishProfiles, readProfiles, type DraftProfile } from './encounterDraft';
import { Advanced, useDraft } from './Fields';
import { RacialArsenalPanel } from './RacialArsenalPanel';
import { FieldActions, SensedList } from './FieldActions';
import { hasTalent } from './mesa';
import { useRef, useState, type FormEvent } from 'react';
import { RegenerationForm, type RegenerationQuote } from './RegenerationForm';
import { api } from './api';
import { Confirmation, Help } from './components';
import { CombatScorePanel } from './CombatScorePanel';
import { CombatVitals, StrahlAmplification, type VitalPreview } from './CombatVitals';
import type { Command, Mesa } from './mesa';
import { defenseNames, eventNames, fieldAct, maneuverNames, rewardAmount, rewardText, talentKind, type CombatView } from './combat';
import { extrasOf, FollowChoice, followOf, HeavyChoice, heavyOf, ManeuverExtras, TalentActions, TalentManeuvers } from './TalentCombat';

type Preview = VitalPreview & { regeneration?: RegenerationQuote | null; summary: string; actionCost: number | null; energyCost: number; movementCost: number; spendsReaction: boolean };
const data = (e: FormEvent<HTMLFormElement>) => { e.preventDefault(); return new FormData(e.currentTarget); };
const text = (d: FormData, key: string) => String(d.get(key) ?? '');
const position = (d: FormData) => ({ x: Number(d.get('x')), y: Number(d.get('y')), z: Number(d.get('z')) });

export function CombatPanel({ mesa, busy, command, reactionOnly = false }: { mesa: Mesa; busy: boolean; command: (input: Command, revision?: number) => Promise<boolean>; reactionOnly?: boolean }) {
  const encounter = (mesa.encounters ?? []).find(e => !e.ended) ?? (mesa.encounters ?? []).at(-1);
  return <section className="panel" aria-label="Combate"><h2>Combate</h2>
    <Help topic="combat" />
    {encounter && <EncounterPanel key={encounter.id} mesa={mesa} e={encounter} busy={busy} command={command} reactionOnly={reactionOnly} />}
    {(!encounter || encounter.ended) && <p>Nenhum encontro em andamento.</p>}
    {mesa.isGameMaster && (!encounter || encounter.ended) && <CreateEncounter mesa={mesa} busy={busy} command={command} />}
  </section>;
}
type EventView = CombatView['events'][number];
function EventLine({ evt, name }: { evt: EventView; name: (id: string) => string }) {
  return <li>{evt.kind === 'correction' ? 'Correção auditada' : evt.kind === 'rules_migrated' ? 'Revisões migradas' : evt.kind === 'teams_changed' ? 'Alianças atualizadas' : eventNames[evt.kind] ?? 'Evento'}{evt.actorId && ` · ${name(evt.actorId)}`}{evt.natural !== null && ` · d20 ${evt.natural}`}{evt.attackTotal !== null && ` · total ${evt.attackTotal}`}{(evt.kind === 'awakening' || evt.kind === 'awakening_hidden' || evt.kind === 'resurgence_awakening') && (evt.hit ? ' · despertou' : ' · permanece inconsciente')}{evt.critical && ' · crítico'}{evt.echo && ' · Eco'}{evt.effective !== null && ` · HP efetivo ${evt.effective}`}{(evt.kind.startsWith('strahl_') || evt.kind === 'energy_analysis') && ` · ${evt.message}`}{evt.corrected && ' · resultado corrigido'}</li>;
}
// A mesa carrega só os eventos recentes; os anteriores ficam no banco e vêm quando alguém pede.
function OlderEvents({ campaign, encounter, name }: { campaign: string; encounter: string; name: (id: string) => string }) {
  const [pages, setPages] = useState<EventView[][]>([]); const [more, setMore] = useState(true); const [state, setState] = useState<'' | 'loading' | string>('');
  async function load() {
    setState('loading');
    try {
      const page = await api<{ events: EventView[]; more: boolean }>(`/api/campaigns/${campaign}/encounters/${encodeURIComponent(encounter)}/events?page=${pages.length}`);
      setPages(old => [page.events, ...old]); setMore(page.more); setState('');
    } catch (error) { setState(error instanceof Error ? error.message : 'Não foi possível carregar.'); }
  }
  const events = pages.flat();
  return <details><summary>Eventos anteriores</summary>
    {events.length > 0 && <ol aria-label="Eventos anteriores de combate">{events.map((evt, i) => <EventLine key={i} evt={evt} name={name} />)}</ol>}
    {pages.length > 0 && events.length === 0 && !more && <p className="muted">Nenhum evento mais antigo.</p>}
    {more && <button type="button" disabled={state === 'loading'} onClick={() => void load()}>Carregar anteriores</button>}
    {state && state !== 'loading' && <p role="alert">{state}</p>}
  </details>;
}
const injuryNames = ['', 'comprometida', 'incapacitada', 'destruída'];
function AnatomyProtection({ value, name, disabled, review }: { value: NonNullable<CombatView['anatomyProtection']>; name: string; disabled: boolean; review: (region?: string) => void }) {
  return <fieldset disabled={disabled}><legend>Proteger {name}</legend>
    <p>O golpe vai deixar a região <strong>{value.regionName}</strong> {injuryNames[value.severity]}. Escolha um membro para pôr na frente ou deixe passar. O teste é 1d20 {value.bonus < 0 ? '−' : '+'} {Math.abs(value.bonus)}, sem gastar reação. O dano no HP não muda.</p>
    {value.penetrates && <p>Este golpe atravessa a proteção: mesmo com sucesso, a região original também é ferida.</p>}
    <div className="actions">{value.options.map(o => <button type="button" key={o.id} onClick={() => review(o.id)}>Proteger com {o.name}</button>)}
      <button type="button" onClick={() => review()}>Deixar passar</button></div>
  </fieldset>;
}
function DamageReroll({ value, name, target, disabled, review, undo }: { undo?: () => void; value: NonNullable<CombatView['damageReroll']>; name: string; target: string; disabled: boolean; review: (again: boolean) => void }) {
  return <fieldset disabled={disabled}><legend>Dano de {name}</legend>
    <p>O golpe{target && ` em ${target}`} acertou. Dados de dano: <strong>{value.rolls.map(r => r.value).join(' + ')} = {value.total}</strong>. Você pode rerrolar todos e ficar com o melhor total.</p>
    <p>Rerrolar gasta um uso, mesmo que saia pior. Restam {value.remaining} até o próximo descanso curto.</p>
    <div className="actions"><button type="button" onClick={() => review(true)}>Rerrolar o dano</button><button type="button" onClick={() => review(false)}>Ficar com {value.total}</button>{undo && <button type="button" onClick={undo}>Voltar ao passo anterior</button>}</div>
  </fieldset>;
}
function CreateEncounter({ mesa, busy, command }: { mesa: Mesa; busy: boolean; command: (input: Command, revision?: number) => Promise<boolean> }) {
  const [error, setError] = useState(''); const { draft, broken, text: json, set, type } = useDraft<DraftProfile[]>([], readProfiles); const [unit, setUnit] = useState('');
  const focus = useRef<HTMLButtonElement | null>(null);
  const [pending, setPending] = useState<{ input: Command; preview: Preview; revision: number } | null>(null);
  return <details><summary>Preparar encontro (mestre)</summary>
    <p>Marque quem vai lutar e confira cada um. Armas, armadura e escudo em uso, e as capacidades raciais já preparadas, entram sozinhos.</p>
    <form onSubmit={ev => {
      const d = data(ev); setError('');
      const reward = unit ? rewardAmount(text(d, 'reward')) : null;
      if (reward && 'error' in reward) { setError(reward.error); return; }
      const reason = text(d, 'reason'), who = (id: string) => mesa.characters.find(c => c.id === id)?.name ?? 'Participante';
      const problem = broken ? 'Confira o JSON dos perfis.' : encounterProblem(draft, who, id => mesa.characters.find(c => c.id === id)?.sheet?.canEnterEncounter === false);
      if (problem) { setError(problem); return; }
      const input: Command = { action: 20, combatChange: { action: 0, name: text(d, 'name'), reason, profiles: finishProfiles(draft, reason), ...(reward ? { reward: { unit: Number(unit), amount: reward.amount } } : {}) } };
      const revision = mesa.revision!;
      void api<Preview>(`/api/campaigns/${mesa.id}/combat-preview`, { ...input, commandId: crypto.randomUUID(), expectedRevision: revision }).then(preview => setPending({ input, preview, revision })).catch(e => setError(String(e.message)));
    }}><label>Nome do encontro<input name="name" required maxLength={100} /></label>
      <EncounterForm mesa={mesa} profiles={draft} set={set} />
      <fieldset><legend>Recompensa de maestria</legend>
        <label>Tipo<select value={unit} onChange={ev => setUnit(ev.target.value)}><option value="">Não configurar</option><option value="0">Percentual (luta comum)</option><option value="1">XP bruto (boss)</option></select></label>
        {unit && <label>{unit === '1' ? 'XP bruto por maestria relevante' : 'Percentual por maestria relevante'}<input name="reward" inputMode="decimal" autoComplete="off" placeholder="12,5" required /></label>}
        <p>Cada participante relevante recebe o valor inteiro em cada maestria relevante. Ela é paga sozinha no fim do combate a quem atacou com a maestria e tem aptidão registrada. Depois de criar o encontro, a escolha não muda.</p>
      </fieldset>
      <label>Fonte e decisões do mestre<textarea name="reason" required maxLength={1000} /></label>
      <Advanced label="Perfis aprovados (JSON)" text={json} type={type}>
        <button type="button" onClick={() => set(mesa.characters.filter(c => c.sheet?.resources).map((c, i) => ({ characterId: c.id, position: { x: i, y: 0, z: 0 }, source: '', manualGeometryApproved: false, ...preparedFor(mesa, c) })))}>Listar fichas inicializadas no rascunho</button>
        <p>Cada perfil exige characterId, position, source, manualGeometryApproved=true e attacks. Cada ataque exige id, name, source, version, attribute e dice. Armas referenciam weaponId; seus dados vêm da revisão verificada. Golpe desarmado pode apontar em gearId a luva, manopla, garra ou greva que o reforça. Num modelo com regras próprias, o ataque pode escolher form (0 cortante, 1 perfurante, 2 contundente, 3 projétil) entre as formas da arma e twoHanded=true quando ela tem dado de duas mãos e não há escudo; faixa de armadura e bônus de escudo vêm do modelo e somam aos bônus do perfil. Variantes finais conhecidas podem ser vinculadas por strahlVariants (lista de id e version, uso reservado ao mestre). Salvas conhecidas podem ser vinculadas por strahlSalvos (lista de id e version das definições aprovadas, com política individual). Regeneração pode ser vinculada por regeneration (id e version da definição aprovada). Trwanie pode ser vinculado por trwanie (objeto id e version de definição aprovada). Arsenal racial usa racialCapabilities (lista de id e version das definições aprovadas com targeting.racial). Voo exige anatomy com regiões funcionais e racialFlight no perfil da arena; não crie uma maestria de Voo, Instinto ou Zbrojownia. Hartowanie pode ser vinculado por hartowanie (objeto id e version da definição aprovada). Arsenal racial usa racialCapabilities (lista de id/version das definições verificadas). Asas devem constar na anatomia para voo. Os identificadores das fichas aparecem no rascunho. O guia técnico local detalha os campos opcionais.</p></Advanced>
      <button ref={focus} disabled={busy}>Revisar encontro</button>
    </form>{error && <p role="alert">{error}</p>}
    {pending && <Confirmation title="Confirmar encontro?" confirmLabel="Criar encontro" pending={busy} returnFocusTo={focus} onClose={() => setPending(null)} onConfirm={() => { void command(pending.input, pending.revision).then(ok => { if (ok) setPending(null); }); }}><p>{pending.preview.summary}</p></Confirmation>}
  </details>;
}
function EncounterPanel({ mesa, e, busy, command, reactionOnly }: { mesa: Mesa; e: CombatView; busy: boolean; command: (input: Command, revision?: number) => Promise<boolean>; reactionOnly: boolean }) {
  const [error, setError] = useState(''); const [loading, setLoading] = useState(false);
  const [amplify, setAmplify] = useState(false);
  const [reason, setReason] = useState(''); const [physical, setPhysical] = useState(''); const [firstEcho, setFirstEcho] = useState(false);
  const focus = useRef<HTMLButtonElement | null>(null);
  const [pending, setPending] = useState<{ input: Command; preview: Preview; revision: number } | null>(null);
  const name = (id: string | null) => mesa.characters.find(c => c.id === id)?.name ?? 'Participante';
  const controlled = e.profiles.filter(p => mesa.characters.some(c => c.id === p.characterId && c.canControl));
  const ownTurn = !reactionOnly && e.turn && controlled.some(p => p.characterId === e.turn!.characterId) ? e.turn : null;
  const spatial = mesa.arena?.encounterId === e.id;
  const acting = e.profiles.find(p => p.characterId === ownTurn?.characterId);
  const own = mesa.assets?.items.filter(i => i.ownerCharacterId === ownTurn?.characterId && !i.destroyed) ?? [];
  const mechanics = (item: { modelId: string; modelVersion: string }) => mesa.assets?.models.find(m => m.id === item.modelId && m.version === item.modelVersion)?.mechanics;
  // 19 é o perk que troca a ação principal do empurrão pela bônus.
  const shove = own.some(i => { const pin = mesa.assets?.models.find(m => m.id === i.modelId && m.version === i.modelVersion)?.perk; return pin && mesa.assets?.perks?.find(p => p.id === pin.id && p.version === pin.version)?.rule?.effect === 19; });
  const magazines = own.filter(i => (mechanics(i)?.magazine ?? 0) > i.ammunition);
  const stacks = own.filter(i => i.quantity > 0 && magazines.some(m => m.id !== i.id && mechanics(m)?.ammunitionType === mechanics(i)?.ammunitionType));
  const salvoDefinitions = (acting?.strahlSalvos ?? []).flatMap(pin => (mesa.assets?.private?.catalog?.manifestations ?? mesa.assets?.definitions ?? []).filter(d => d.id === pin.id && d.version === pin.version && d.verified && d.targeting?.strahlSalvo != null));
  const variantDefinitions = (acting?.strahlVariants ?? []).flatMap(pin => (mesa.assets?.private?.catalog?.manifestations ?? mesa.assets?.definitions ?? []).filter(d => d.id === pin.id && d.version === pin.version && d.verified && d.targeting?.strahlVariant != null));
  const ascension = mesa.isGameMaster && ownTurn ? mesa.characters.find(c => c.id === ownTurn.characterId)?.sheet?.private : null;
  const stage = ascension?.racialIdentity?.stage;
  const ascensionLimit = stage === 1 ? 3 : stage === 2 ? 6 : stage === 3 ? 10 : null;
  const finiteAscension = ascension?.racialIdentity?.origin === 1 && ascensionLimit !== null;
  const remainingAscension = ascensionLimit !== null && ascension?.ascensionUsage != null ? ascensionLimit - ascension.ascensionUsage.spentRounds : null;
  const reactor = e.profiles.find(p => p.characterId === e.reaction?.reactorId);
  const opportunityAttacks = reactor?.attacks.filter(a => e.reaction?.eligibleAttackIds == null || e.reaction.eligibleAttackIds.includes(a.id));
  const targets = (actor?: string) => e.participants.filter(p => p.characterId !== actor).map(p => <option key={p.characterId} value={p.characterId}>{name(p.characterId)}</option>);
  async function review(change: Record<string, unknown>) {
    if (document.activeElement instanceof HTMLButtonElement) focus.current = document.activeElement;
    setError(''); setLoading(true);
    try {
      const chosen = typeof change.attackId === 'string' ? (change.action === 3 ? reactor : acting)?.attacks.find(a => a.id === change.attackId) : null;
      const combatChange = { ...change, ...(chosen?.strahl && amplify && (chosen.strahlAmplificationUses ?? 0) > 0 ? { strahlAmplified: true } : {}), encounterId: e.id, ...(mesa.isGameMaster ? { reason, ...(physical.trim() && (![30, 31, 32, 33, 34, 35, 36, 37, 38, 39].includes(Number(change.action)) || change.action === 37 && e.regenerationWindow?.mode === 2) ? { physicalRolls: JSON.parse(physical) as unknown } : {}), ...(firstEcho && change.action !== 40 && change.action !== 49 && change.action !== 28 && change.action !== 29 && ![30, 31, 32, 33, 34, 35, 36, 37, 38, 39].includes(Number(change.action)) && e.reaction?.kind !== 'strahl-salvo' && e.reaction?.kind !== 'strahl-variant' ? { authorizeFirstEcho: true } : {}) } : {}) };
      const input: Command = { action: 20, targetId: typeof change.actorId === 'string' ? change.actorId : undefined, combatChange };
      const preview = await api<Preview>(`/api/campaigns/${mesa.id}/combat-preview`, { ...input, commandId: crypto.randomUUID(), expectedRevision: e.revision });
      setPending({ input, preview, revision: e.revision });
    } catch (err) { setError(err instanceof Error ? err.message : 'Confira os campos.'); }
    finally { setLoading(false); }
  }
  const disabled = busy || loading;
  const maintenance = e.divineMaintenance;
  const protection = e.anatomyProtection;
  const reroll = e.damageReroll;
  const recovery = e.regenerationWindow;
  const recoveryView = e.participants.find(p => p.characterId === recovery?.actorId)?.regeneration;
  function action(label: string, code: number) { return <button disabled={disabled} onClick={ev => { focus.current = ev.currentTarget; void review({ action: code, actorId: ownTurn?.characterId }); }}>{label}</button>; }
  const parcelIds = (d: FormData) => text(d, 'parcels').split(',').map(s => s.trim()).filter(Boolean);
  return <><h3>{e.name}</h3><p>Rodada {e.round} · {e.ended ? 'Encerrado' : maintenance ? 'Aguardando prioridade de manutenção' : e.started ? `Turno de ${name(e.activeCharacterId)}${e.turn?.extra ? ' (extra)' : ''}` : 'Preparado'}</p>
    {mesa.isGameMaster && !reactionOnly && <p>Recompensa de maestria: {rewardText(e.private?.reward)}{e.private?.reward && (e.ended ? ' · paga no encerramento' : ' · paga no fim do combate')}</p>}
    {!reactionOnly && <CombatScorePanel e={e} name={name} />}
    {!reactionOnly && <ul>{e.participants.map(p => <li key={p.characterId}><strong>{name(p.characterId)}</strong> · posição ({p.position.x}, {p.position.y}, {p.position.z}){p.reactionsRemaining !== null && ` · reações ${p.reactionsRemaining}`}
      {mesa.characters.find(c => c.id === p.characterId)?.sheet && <p>HP: {mesa.characters.find(c => c.id === p.characterId)!.sheet!.currentHp} / {mesa.characters.find(c => c.id === p.characterId)!.sheet!.hpMaximum} · Energy: {mesa.characters.find(c => c.id === p.characterId)!.sheet!.currentEnergy}</p>}
      {p.hartowanieActive === true && <span> · Hartowanie ativo</span>}{p.trwanie?.active && <span> · Trwanie ativo: {p.trwanie.remainingRounds} rodadas restantes; {p.trwanie.nextMaintenanceAt === null ? 'sem manutenção antes de expirar' : `próxima manutenção em ${p.trwanie.nextMaintenanceAt}s`}{p.trwanie.temporaryReconstruction && ' · reconstrução temporária Mestre'}{p.trwanie.deferredDamage !== null && ` · dano diferido ${p.trwanie.deferredDamage}`}</span>}
      {p.conditions?.length ? <span> · {p.conditions.map(c => c.definitionId === 'unconscious' ? 'Inconsciente (teste de despertar)' : `${c.definitionId} (${c.remaining})`).join(', ')}</span> : null}
      {p.anatomy?.length ? <details><summary>Anatomia de {name(p.characterId)}</summary>{p.anatomy.map(r => <p key={r.id}>{r.name}: {r.functional ? 'funcional' : 'indisponível'} · gravidade {r.severity}</p>)}</details> : null}</li>)}</ul>}
    {!reactionOnly && <SensedList sensed={e.sensed} name={name} />}
    {mesa.isGameMaster && !e.ended && <fieldset><legend>Autorização do mestre</legend><label>Motivo da ação<input value={reason} onChange={ev => setReason(ev.target.value)} maxLength={1000} required /></label>
      <details><summary>Dados físicos e primeiro Eco</summary><p>Somente o mestre informa faces naturais, em ordem de consumo. O servidor calcula modificadores e consequências. Deixe vazio para dados digitais.</p>
        <label>Rolagens físicas (JSON)<textarea placeholder={'[{"sides":20,"value":15}]'} value={physical} onChange={ev => setPhysical(ev.target.value)} /></label><label className="checkbox"><input type="checkbox" checked={firstEcho} onChange={ev => setFirstEcho(ev.target.checked)} />Autorizar primeiro Eco narrativo se elegível</label></details></fieldset>}
    {e.started && !e.ended && <RacialArsenalPanel mesa={mesa} encounter={e} disabled={disabled || !!maintenance || !!recovery || !!protection || !!reroll} review={change => void review(change)} />}
    {maintenance && !e.ended && <fieldset><legend>Prioridade de manutenção de {name(maintenance.actorId)}</legend>
      <p>Rodada {maintenance.round}: não há Energy ou Limite suficiente para manter ambas. A rodada aguarda sua confirmação. Encerrar Trwanie liquida o dano acumulado.</p>
      <button type="button" disabled={disabled || mesa.table?.paused || !maintenance.offer.canKeepHartowanie} onClick={() => void review({ action: 35, actorId: maintenance.actorId, divineMaintenanceId: maintenance.id, divineMaintenancePriority: 1 })}>Revisar manter Hartowanie ({maintenance.offer.hartowanieCost} Energy)</button>
      <button type="button" disabled={disabled || mesa.table?.paused || !maintenance.offer.canKeepTrwanie} onClick={() => void review({ action: 35, actorId: maintenance.actorId, divineMaintenanceId: maintenance.id, divineMaintenancePriority: 2 })}>Revisar manter Trwanie ({maintenance.offer.trwanieCost} Energy)</button>
    </fieldset>}
    {!e.started && mesa.isGameMaster && action('Revisar iniciativa', 1)}
    {e.reaction && !e.ended && <fieldset><legend>Reação pendente de {name(e.reaction.reactorId)}</legend><p>Escolha antes da resolução. A prévia não revela a rolagem futura. {e.reaction.interruption && 'É um disparo de interrupção: seu golpe espera e continua se você ainda puder agir.'} {e.reaction.kind === 'strahl-variant' && 'Defesa individual. Energy, ação, reações e impactos serão liquidados juntos.'} {e.reaction.kind === 'strahl-salvo' && 'Esta escolha vale somente para este feixe. Energy, ação, reações e impactos serão liquidados juntos após todas as escolhas.'}</p>
      {e.reaction.trwanieAvailable && <button type="button" disabled={disabled} onClick={() => void review({ action: 34, actorId: e.reaction!.reactorId, trwanieWindowId: e.reaction!.id })}>Revisar Trwanie Expert como reação</button>}{e.reaction.trwanieCommitted && <p>Trwanie Expert confirmado antes do acerto. Reação já comprometida; prossiga sem outra defesa.</p>}
      {e.reaction.canIntercept && <form onSubmit={ev => { const d = data(ev); void review({ action: 42, actorId: e.reaction!.reactorId, destination: position(d) }); }}><p>Lâminas longas, Mestre: entre na frente e vire o alvo. Escolha um ponto a até 1,5 m de quem você protege. Gasta a reação.</p><Coordinates /><button disabled={disabled || mesa.table?.paused}>Revisar interceptação</button></form>}
      {e.reaction.canGuard && <button type="button" disabled={disabled || mesa.table?.paused} onClick={() => void review({ action: fieldAct.guard, actorId: e.reaction!.reactorId })}>Bloquear pelo aliado ao lado (gasta a reação)</button>}
      {e.reaction.interruptAttackIds && <form onSubmit={ev => { const d = data(ev); void review({ action: 43, actorId: e.reaction!.reactorId, attackId: text(d, 'shot') }); }}><label>Disparo de interrupção<select name="shot">{reactor?.attacks.filter(a => e.reaction!.interruptAttackIds!.includes(a.id)).map(a => <option key={a.id} value={a.id}>{a.name}</option>)}</select></label><button disabled={disabled || mesa.table?.paused}>Revisar disparo</button></form>}
      <form onSubmit={ev => { const d = data(ev); const defense = Number(d.get('defense')); void review({ action: 3, actorId: e.reaction!.reactorId, defense, ...(e.reaction!.kind === 'strahl-salvo' ? { salvoWindowId: e.reaction!.id } : {}), ...(e.reaction!.kind === 'strahl-variant' ? { variantWindowId: e.reaction!.id } : {}), ...(e.reaction!.kind.includes('movement') && defense === 8 ? { attackId: text(d, 'attackId') } : {}), ...(d.has('anchor') ? { usePerk: true } : {}), ...(d.has('halve') && (defense === 2 || defense === 4) ? { halveBlocked: true } : {}), ...(d.has('step') && defense === 1 ? { destination: position(d) } : {}), ...(d.has('twin') && defense === 8 ? { useTalent: true } : {}), ...strikeOf(d) }); }}>
        <label>Defesa<select name="defense">{e.reaction.choices.map(c => <option key={c} value={c}>{defenseNames[c]}</option>)}</select></label>
        {e.reaction.kind.includes('movement') && opportunityAttacks && opportunityAttacks.length > 0 && <label>Ataque de oportunidade<select name="attackId">{opportunityAttacks.map(a => <option key={a.id} value={a.id}>{a.name}</option>)}</select></label>}
        {e.reaction.canHalveBlocked && <label className="checkbox"><input type="checkbox" name="halve" />Se bloquear, cortar pela metade o dano que passar (gasta o uso do talento se o Bloqueio segurar)</label>}
        {e.reaction.canStrikeTwice && <label className="checkbox"><input type="checkbox" name="twin" />Na oportunidade, golpear também com a segunda arma</label>}
        {e.reaction.evasiveStep != null && <details><summary>Passo depois da Esquiva</summary><label className="checkbox"><input type="checkbox" name="step" />Se esquivar, andar até {e.reaction.evasiveStep} m sem abrir oportunidade</label><Coordinates /></details>}
        {e.reaction.canAnchor && <label className="checkbox"><input type="checkbox" name="anchor" />Firmar os pés com o perk da peça (gasta a reação)</label>}
        <ResponseChoice options={e.reaction.cyberOptions} energy={mesa.cybernetics?.bodies.find(b => b.characterId === e.reaction!.reactorId)?.canPayWithEnergy} />
        <StrahlAmplification remaining={opportunityAttacks?.find(a => a.strahl)?.strahlAmplificationUses} checked={amplify} onChange={setAmplify} /><button disabled={disabled || mesa.table?.paused}>Revisar reação</button></form></fieldset>}
    {reroll && !e.ended && <DamageReroll key={reroll.id} value={reroll} name={name(reroll.actorId)} target={reroll.targetId ? name(reroll.targetId) : ''} disabled={disabled || !!mesa.table?.paused} undo={mesa.isGameMaster ? () => void review({ action: 17 }) : undefined}
      review={again => void review({ action: 49, actorId: reroll.actorId, damageWindowId: reroll.id, ...(again ? { rerollDamage: true } : {}) })} />}
    {protection && !e.ended && <AnatomyProtection key={protection.id} value={protection} name={name(protection.defenderId)} disabled={disabled || !!mesa.table?.paused}
      review={regionId => void review({ action: 40, actorId: protection.defenderId, anatomyWindowId: protection.id, ...(regionId ? { regionId } : {}) })} />}
    {recovery && recoveryView && !protection && <fieldset disabled={disabled || mesa.table?.paused}><legend>{recovery.mode === 2 ? "Recuperação vital pendente" : "Instinto de Sobrevivência pendente"}</legend>
      <RegenerationForm key={recovery.id} value={recoveryView} disabled={false} window={recovery} review={regeneration => void review({ action: 37, actorId: recovery.actorId, regenerationWindowId: recovery.id, regenerationAccepted: true, regeneration })} />
      <button type="button" onClick={() => void review({ action: 37, actorId: recovery.actorId, regenerationWindowId: recovery.id, regenerationAccepted: false })}>Revisar recusa da recuperação</button>
    </fieldset>}
    {ownTurn && !e.reaction && !e.regenerationWindow && !protection && !reroll && !e.ended && <fieldset disabled={mesa.table?.paused}><legend>Ações de {name(ownTurn.characterId)}</legend><p>Principal: {ownTurn.mainAvailable ? 'disponível' : 'usada'} · Bônus: {ownTurn.bonusAvailable ? 'disponível' : 'usado'} · Movimento: {ownTurn.movementRemaining} m</p>
      {!spatial && <form onSubmit={ev => { const d = data(ev); void review({ action: 2, actorId: ownTurn.characterId, targetId: text(d, 'target'), attackId: text(d, 'attack'), ...(text(d, 'region') ? { regionId: text(d, 'region') } : {}), ...(d.has('perk') ? { usePerk: true } : {}), ...strikeOf(d), ...heavyOf(d), ...followOf(d, e.followOptions) }); }}>
        <StrahlAmplification remaining={acting?.attacks.find(a => a.strahl)?.strahlAmplificationUses} checked={amplify} onChange={setAmplify} /><label>Ataque<select name="attack" required>{acting?.attacks.map(a => <option key={a.id} value={a.id}>{a.name} ({a.reachMetres ?? 2} m)</option>)}</select></label><label>Alvo do ataque<select name="target" required>{targets(ownTurn.characterId)}</select></label><label>Região direcionada (opcional)<input name="region" /></label>{e.perkAttackIds && <label className="checkbox"><input type="checkbox" name="perk" />Usar o perk declarado da arma neste ataque</label>}<StrikeChoice mesa={mesa} actor={ownTurn.characterId} /><HeavyChoice options={e.heavyOptions} /><FollowChoice options={e.followOptions} attacks={acting?.attacks} /><button disabled={disabled}>Revisar ataque</button></form>}
      <CyberActions key={`cyber:${ownTurn.characterId}`} mesa={mesa} e={e} actor={ownTurn.characterId} disabled={disabled} review={change => void review(change)} />
      {salvoDefinitions.length > 0 && <StrahlSalvoForm key={ownTurn.characterId} definitions={salvoDefinitions} candidates={e.participants.filter(p => p.characterId !== ownTurn.characterId).map(p => ({ id: p.characterId, name: name(p.characterId) }))} disabled={disabled || !ownTurn.mainAvailable} onReview={(salvo, amplified) => void review({ action: 28, actorId: ownTurn.characterId, salvo, strahlAmplified: amplified })} />}
      {variantDefinitions.length > 0 && <StrahlVariantForm key={`variant:${ownTurn.characterId}`} definitions={variantDefinitions} gm={mesa.isGameMaster} drainOptions={e.drainAllocations?.find(a => a.characterId === ownTurn.characterId)?.options ?? []} candidates={e.participants.filter(p => p.characterId !== ownTurn.characterId).map(p => ({ id: p.characterId, name: name(p.characterId) }))} spatial={spatial} disabled={disabled || !ownTurn.mainAvailable} onReview={(variant, amplified) => void review({ action: 29, actorId: ownTurn.characterId, variant, strahlAmplified: amplified })} />}
      {e.participants.find(p => p.characterId === ownTurn.characterId)?.trwanie && <fieldset><legend>Trwanie</legend>{(() => { const t = e.participants.find(p => p.characterId === ownTurn.characterId)!.trwanie!; return <><p>Rank {t.rank}: duração máxima {t.maximumRounds} rodadas; ativação prevista {t.activationCost ?? 'a resolver'} Energy. {t.rank >= 4 && 'Expert: ativação na janela de reação antes do acerto.'} {t.rank === 5 && 'Mestre: reconstrução anatômica temporária sem cura.'}</p>{t.active ? <button type="button" disabled={disabled || !t.canEnd} onClick={() => void review({ action: 33, actorId: ownTurn.characterId })}>Revisar encerramento de Trwanie</button> : <button type="button" disabled={disabled || !t.canActivate} onClick={() => void review({ action: 32, actorId: ownTurn.characterId })}>Revisar ativação de Trwanie</button>}</>; })()}</fieldset>}
      {e.participants.find(p => p.characterId === ownTurn.characterId)?.regeneration && <RegenerationForm value={e.participants.find(p => p.characterId === ownTurn.characterId)!.regeneration!} free={hasTalent(mesa, ownTurn.characterId, talentKind.freeRegeneration)} disabled={disabled || !ownTurn.bonusAvailable && !hasTalent(mesa, ownTurn.characterId, talentKind.freeRegeneration) || mesa.characters.find(c => c.id === ownTurn.characterId)?.sheet?.resources?.life !== 1} review={(regeneration, free) => void review({ action: 36, actorId: ownTurn.characterId, regeneration, ...(free ? { useTalent: true } : {}) })} />}
      {acting?.hartowanie && <fieldset><legend>Hartowanie</legend>
        {e.participants.find(p => p.characterId === ownTurn.characterId)?.hartowanieActive === true ? <><p>Proteção ativa.</p><button type="button" disabled={disabled} onClick={() => void review({ action: 31, actorId: ownTurn.characterId })}>Revisar encerramento do Hartowanie</button></> : <><p>Ativação pessoal: ação bônus. Manutenção na rodada global seguinte.</p><button type="button" disabled={disabled || !ownTurn.bonusAvailable} onClick={() => void review({ action: 30, actorId: ownTurn.characterId })}>Revisar Hartowanie</button></>}
      </fieldset>}
      {finiteAscension && !e.private?.roundDue && <fieldset><legend>Ascensão convencional (reservado)</legend>
        <p>Forma: {ascension?.conventionalAscensionActive === true ? 'Ativa' : ascension?.conventionalAscensionActive === false ? 'Inativa' : 'Não confirmada'}. Rodadas restantes: {remainingAscension ?? 'Desconhecidas'} (antes do débito pendente).</p>
        {ascension?.conventionalAscensionActive === true ? action('Desativar Ascensão', 24) : ascension?.conventionalAscensionActive === false && remainingAscension !== null && remainingAscension > 0 ? <><p>Ativação: {stage === 3 ? 'ação bônus' : 'uma ação inteira de movimento'}. Sem custo de Energy.</p>{action('Ativar Ascensão', 23)}</> : <p>Confirme a forma e o orçamento disponível na ficha antes de ativar.</p>}
      </fieldset>}
      <div className="actions">{action('Postura', 6)}{action('Dash', 7)}{action('Desengajar', 8)}{action('Levantar', 20)}{action('Adiar turno', 15)}{action('Encerrar turno', 4)}</div>
      <details><summary>Reforço passivo na janela aprovada</summary><p>O mestre precisa abrir a janela antes da primeira ação. Distribuir não concede reforço ativo.</p><form onSubmit={ev => { const d = data(ev); void review({ action: 21, actorId: ownTurn.characterId, passive: [0, 1, 2, 3].map(attribute => ({ attribute, amount: Number(d.get(`passive-${attribute}`)) })) }); }}>
        {['Força', 'Velocidade', 'Constituição', 'Precisão'].map((label, i) => <label key={label}>Passivo em {label}<input name={`passive-${i}`} type="number" min="0" step="any" defaultValue={mesa.characters.find(c => c.id === ownTurn.characterId)?.sheet?.resources?.passive.find(p => p.attribute === i)?.amount ?? 0} required /></label>)}<button disabled={disabled}>Revisar passivo</button>
      </form></details>
      <details><summary>Movimento, ajuda e manobras</summary>{!spatial && <form onSubmit={ev => { const d = data(ev); void review({ action: 5, actorId: ownTurn.characterId, destination: position(d) }); }}><p>Destino em metros no espaço aprovado pelo mestre.</p><Coordinates /><button disabled={disabled}>Revisar movimento</button></form>}
        <form onSubmit={ev => { const d = data(ev); void review({ action: 9, actorId: ownTurn.characterId, targetId: text(d, 'target'), ...(d.has('guarding') ? { useTalent: true } : {}) }); }}><label>Quem ajudar<select name="target">{targets(ownTurn.characterId)}</select></label>{hasTalent(mesa, ownTurn.characterId, talentKind.guardingHelp) && <label className="checkbox"><input type="checkbox" name="guarding" />Ajuda protetora: dificulta o próximo ataque contra o aliado ao lado</label>}<button disabled={disabled}>Revisar ajuda</button></form>
        <form onSubmit={ev => { const d = data(ev); void review({ action: 27, actorId: ownTurn.characterId, targetId: text(d, 'target') }); }}><label>Quem tentar acordar<select name="target" required>{targets(ownTurn.characterId)}</select></label><p>Ação principal, alcance de 2 m. Role 1d20 puro; apenas a primeira ajuda elegível vale para o próximo teste. Não cura.</p><button disabled={disabled || !ownTurn.mainAvailable}>Revisar tentativa de despertar</button></form>
        <form onSubmit={ev => { const d = data(ev); void review({ action: 10, actorId: ownTurn.characterId, targetId: text(d, 'target'), maneuver: Number(d.get('maneuver')), ...(Number(d.get('maneuver')) === 7 ? { maneuverAttribute: Number(d.get('escapeAttribute')) } : {}), destination: position(d), ...extrasOf(d, Number(d.get('maneuver'))), ...(d.has('perk') ? { usePerk: true } : {}) }); }}><label>Manobra<select name="maneuver">{maneuverNames.map((m, i) => <option key={m} value={i}>{m}</option>)}</select></label><label>Alvo da manobra<select name="target">{targets(ownTurn.characterId)}</select></label><label>Atributo para escapar<select name="escapeAttribute"><option value="0">Força e Atletismo</option><option value="1">Velocidade e Acrobacia</option></select></label><Coordinates /><ManeuverExtras extras={e.maneuverExtras} />{shove && <label className="checkbox"><input type="checkbox" name="perk" />Empurrar com ação bônus pelo perk da peça</label>}<button disabled={disabled}>Revisar manobra</button></form></details>
      <TalentManeuvers key={`maneuvers:${ownTurn.characterId}:${e.maneuverOptions?.length ?? 0}`} e={e} actor={ownTurn.characterId} disabled={disabled} review={change => void review(change)} name={name} targets={targets(ownTurn.characterId)} coordinates={<Coordinates />} destination={position} />
      {acting && <FieldActions key={`field:${ownTurn.characterId}`} mesa={mesa} e={e} acting={acting} disabled={disabled} review={change => void review(change)} targets={targets(ownTurn.characterId)} coordinates={<Coordinates />} destination={position} />}
      <TalentActions e={e} actor={ownTurn.characterId} disabled={disabled} review={change => void review(change)} />
      {e.perkOptions?.map(o => <details key={o.itemId}><summary>Perk: {o.name} ({['principal', 'bônus', 'sem custo'][o.cost]})</summary><p>{o.effect}</p><form onSubmit={ev => { const d = data(ev); void review({ action: 44, actorId: ownTurn.characterId, itemId: o.itemId, ...(o.needsAlly ? { targetId: text(d, 'ally') } : {}), ...(o.needsDefense || o.offersAccuracy ? { defense: Number(d.get('defense')) } : {}) }); }}>
        {o.needsAlly && <label>Aliado que recebe<select name="ally" required>{targets(ownTurn.characterId)}</select></label>}
        {(o.needsDefense || o.offersAccuracy) && <label>Onde vale<select name="defense">{o.offersAccuracy ? <><option value="0">Primeiro ataque</option><option value="1">Primeira defesa</option></> : [1, 2, 3].map(i => <option key={i} value={i}>{defenseNames[i]}</option>)}</select></label>}
        <button disabled={disabled}>Revisar perk</button></form></details>)}
      {magazines.length > 0 && <details><summary>Recarregar</summary><form onSubmit={ev => { const d = data(ev); void review({ action: 41, actorId: ownTurn.characterId, itemId: text(d, 'weapon'), ammunitionId: text(d, 'stack') }); }}>
        <label>Arma a recarregar<select name="weapon" required>{magazines.map(i => <option key={i.id} value={i.id}>{i.name} ({i.ammunition} carregadas{i.loaded && `, ${i.loaded}`})</option>)}</select></label><label>Munição<select name="stack" required>{stacks.map(i => <option key={i.id} value={i.id}>{i.name} ({i.quantity})</option>)}</select></label><button disabled={disabled || stacks.length === 0}>Revisar recarga</button></form></details>}
      <details><summary>Interagir com inventário</summary><form onSubmit={ev => { const d = data(ev); void review({ action: 19, actorId: ownTurn.characterId, itemId: text(d, 'item'), itemPosition: text(d, 'position'), consume: d.has('consume') }); }}>
        <label>Cópia<select name="item">{mesa.assets?.items.filter(i => i.ownerCharacterId === ownTurn.characterId).map(i => <option key={i.id} value={i.id}>{i.name}</option>)}</select></label><label>Guardar ou retirar<select name="position"><option value="mão">Mão</option><option value="mochila">Mochila</option><option value="cinto">Cinto</option><option value="chão">Chão</option></select></label><label className="checkbox"><input name="consume" type="checkbox" />Consumir uma unidade (sem efeito de cura presumido)</label><button disabled={disabled}>Revisar interação</button></form></details>
    </fieldset>}
    {!reactionOnly && mesa.isGameMaster && e.started && !e.ended && !maintenance && !recovery && !protection && !reroll && <details><summary>Arbitragem e encerramento</summary>
      <div className="actions">{action('Cancelar resolução pendente', 17)}{e.private?.roundDue && action('Continuar rodada após decisão temporal', 22)}</div>
      <form onSubmit={ev => { const d = data(ev); void review({ action: 14, targetId: text(d, 'target') }); }}><label>Turno extra para<select name="target">{e.participants.map(p => <option key={p.characterId} value={p.characterId}>{name(p.characterId)}</option>)}</select></label><button disabled={disabled}>Revisar turno extra</button></form>
      <form onSubmit={ev => { const d = data(ev); try { void review({ action: 12, targetId: text(d, 'target'), condition: JSON.parse(text(d, 'condition')) as unknown }); } catch { setError('Confira o JSON da condição.'); } }}><label>Afetado<select name="target">{e.participants.map(p => <option key={p.characterId} value={p.characterId}>{name(p.characterId)}</option>)}</select></label><label>Condição aprovada (JSON)<textarea name="condition" required /></label><button disabled={disabled}>Revisar condição</button></form>
      {e.participants.flatMap(p => (p.conditions ?? []).map(c => <button key={`${p.characterId}:${c.id}`} disabled={disabled} onClick={() => void review({ action: 13, targetId: p.characterId, conditionId: c.id })}>Remover {c.definitionId} de {name(p.characterId)}</button>))}
      {ownTurn && <form onSubmit={ev => { const d = data(ev); void review({ action: 11, actorId: ownTurn.characterId, targetId: text(d, 'target'), healId: text(d, 'heal'), parcelIds: parcelIds(d) }); }}><label>Cura registrada<select name="heal">{acting?.heals?.map(h => <option key={h.id} value={h.id}>{h.name}</option>)}</select></label><label>Beneficiário<select name="target">{e.participants.map(p => <option key={p.characterId} value={p.characterId}>{name(p.characterId)}</option>)}</select></label><label>IDs das parcelas em ordem, separados por vírgula (só para regeneração; a cura comum começa sempre pela mais antiga)<input name="parcels" /></label><button disabled={disabled}>Revisar cura</button></form>}
      {e.recoveries.map(r => <form key={r.id} onSubmit={ev => { const d = data(ev); void review({ action: 18, recoveryId: r.id, parcelIds: parcelIds(d) }); }}><p>Recuperação de {name(r.characterId)}: até {r.amount} HP. Em branco, começa pela parcela mais antiga.</p><label>Parcelas da recuperação<input name="parcels" /></label><button disabled={disabled}>Revisar recuperação</button></form>)}
      <button type="button" disabled={disabled} onClick={() => void review({ action: 16 })}>Revisar encerramento</button>
      <p className="muted">Encerrar paga a recompensa de maestria escolhida na criação. Quem ainda não tem aptidão registrada recebe assim que você registrar, na ficha.</p>
      <details><summary>Registro reservado de consequências</summary><pre>{JSON.stringify(e.private?.events, null, 2)}</pre></details>
    </details>}
    {!reactionOnly && <><h3>Eventos autorizados</h3><ol aria-label="Eventos de combate">{e.events.map(evt => <EventLine key={evt.sequence} evt={evt} name={name} />)}</ol><OlderEvents campaign={mesa.id} encounter={e.id} name={name} /></>}
    {loading && <p role="status">Revalidando ação…</p>}{error && <p role="alert" className="error">{error}</p>}
    {pending && pending.revision === e.revision && (mesa.isGameMaster || controlled.some(p => p.characterId === pending.input.targetId)) && <Confirmation title="Confirmar ação de combate?" confirmLabel="Confirmar ação" pending={busy} returnFocusTo={focus} onClose={() => setPending(null)} onConfirm={() => { void command(pending.input, pending.revision).then(ok => { if (ok) { setPending(null); setPhysical(''); setFirstEcho(false); } }); }}>
      <CombatVitals preview={pending.preview} />{pending.preview.regeneration && <p>HP solicitado: {pending.preview.regeneration.requestedHp}; limite: {pending.preview.regeneration.maximumHp}; HP efetivamente regenerado: {pending.preview.regeneration.healedHp}. Parcelas: {pending.preview.regeneration.allocations.map((p, i) => `${i + 1}: ${p.hp} HP`).join("; ")}. Reconstruções: {pending.preview.regeneration.injuryIds.length}.{pending.preview.regeneration.cerebral && " Recuperação cerebral especializada incluída."}</p>}<p>{pending.preview.summary}</p><p>Recurso de ação: {pending.preview.actionCost === null ? 'sem débito de principal/bônus' : ['principal', 'bônus', 'livre'][pending.preview.actionCost]}. Energy conhecida: {pending.preview.energyCost}. Movimento: {pending.preview.movementCost} m. {pending.preview.spendsReaction ? (e.reaction?.kind === 'strahl-salvo' || e.reaction?.kind === 'strahl-variant') ? 'Reserva uma reação para este impacto, se disponível na resolução.' : 'Consome uma reação.' : ''}</p>
      {pending.revision !== e.revision && <p role="alert">O encontro mudou. Feche a prévia e revise novamente.</p>}
    </Confirmation>}
  </>;
}
function Coordinates() { return <div className="actions">{['x', 'y', 'z'].map(axis => <label key={axis}>Coordenada {axis.toUpperCase()}<input name={axis} type="number" step="any" defaultValue="0" required /></label>)}</div>; }

function StrahlSalvoForm({ definitions, candidates, disabled, onReview }: {
  definitions: { id: string; version: string; name: string; targeting?: { strahlSalvo?: number | null } }[];
  candidates: { id: string; name: string }[]; disabled: boolean;
  onReview: (salvo: { definition: { id: string; version: string }; targets: string[] }, amplified: boolean) => void;
}) {
  const [selected, setSelected] = useState(0);
  const [groups, setGroups] = useState([{ target: candidates[0]?.id ?? '', count: 1 }]);
  const [amplified, setAmplified] = useState(false);
  const definition = definitions[selected] ?? definitions[0];
  const single = definition.targeting?.strahlSalvo === 0;
  const active = single ? groups.slice(0, 1) : groups;
  const total = active.reduce((n, g) => n + g.count, 0);
  // Guarda de alocação da UI, superior ao número representável pela curva decimal ×1,5.
  const valid = total > 0 && total <= 150 && active.every(g => Number.isInteger(g.count) && g.count > 0 && candidates.some(c => c.id === g.target));
  return <fieldset><legend>Salvas de Strahl</legend>
    <form onSubmit={ev => { ev.preventDefault(); if (valid) onReview({ definition: { id: definition.id, version: definition.version }, targets: active.flatMap(g => Array<string>(g.count).fill(g.target)) }, amplified); }}>
      <label>Variante<select value={selected} onChange={ev => setSelected(Number(ev.target.value))}>{definitions.map((d, i) => <option key={`${d.id}:${d.version}`} value={i}>{d.name}</option>)}</select></label>
      <p>{single ? 'Todos os feixes vão para o mesmo alvo.' : 'Os grupos são disparados na ordem abaixo; o mesmo alvo pode aparecer mais de uma vez.'} Sem sacrifício vital. A resolução não aproxima o conjurador automaticamente. A confirmação revalida a cena real; se não for possível disparar, consulte o mestre.</p>
      {active.map((g, i) => <div key={i} className="actions"><label>Alvo do grupo {i + 1}<select required value={g.target} onChange={ev => setGroups(old => old.map((x, j) => j === i ? { ...x, target: ev.target.value } : x))}>{candidates.map(c => <option key={c.id} value={c.id}>{c.name}</option>)}</select></label>
        <label>Feixes do grupo {i + 1}<input type="number" min={1} max={150} step={1} required value={g.count} onChange={ev => setGroups(old => old.map((x, j) => j === i ? { ...x, count: Number(ev.target.value) } : x))} /></label>
        {!single && groups.length > 1 && <button type="button" onClick={() => setGroups(old => old.filter((_, j) => i !== j))}>Remover grupo {i + 1}</button>}</div>)}
      {!single && groups.length < 150 && <button type="button" onClick={() => setGroups(old => [...old, { target: candidates[0]?.id ?? '', count: 1 }])}>Adicionar grupo de feixes</button>}
      <label className="checkbox"><input type="checkbox" checked={amplified} onChange={ev => setAmplified(ev.target.checked)} />Ativar DM04 para a salva inteira (se adquirido e disponível)</label>
      <p>Total: {total} feixes. Dados físicos só na confirmação que efetivamente resolve a salva; deixe vazios nas escolhas intermediárias.</p>
      <button disabled={disabled || !valid}>Revisar salva</button>
    </form>
  </fieldset>;
}

function StrahlVariantForm({ definitions, candidates, spatial, disabled, gm, drainOptions, onReview }: {
  definitions: { id: string; version: string; name: string; targeting?: { strahlVariant?: number | null } }[];
  candidates: { id: string; name: string }[]; spatial: boolean; disabled: boolean; gm: boolean; drainOptions: { id: string; remaining: number }[];
  onReview: (variant: Record<string, unknown>, amplified: boolean) => void;
}) {
  const [selected, setSelected] = useState('');
  const [allocation, setAllocation] = useState<string[]>([]);
  const currentAllocation = allocation.filter(id => drainOptions.some(p => p.id === id));
  const definition = definitions.find(d => `${d.id}:${d.version}` === selected) ?? definitions[0];
  if (!definition) return null;
  const area = definition.targeting?.strahlVariant === 0;
  return <form onSubmit={ev => {
    const d = data(ev);
    const parcels = gm ? text(d, 'drainParcels').split(',').map(x => x.trim()).filter(Boolean) : currentAllocation;
    onReview({ definition: { id: definition.id, version: definition.version }, ...(area ? { aim: position(d) } : { targetId: text(d, 'target'), ...(parcels.length ? { drainParcels: parcels } : {}) }) }, d.get('amplified') === 'on');
  }}>
    <fieldset><legend>{gm ? 'Vernichtung / Lebensraub (mestre)' : 'Vernichtung / Lebensraub'}</legend>
      <label>Variante<select value={`${definition.id}:${definition.version}`} onChange={ev => setSelected(ev.target.value)}>{definitions.map(d => <option key={`${d.id}:${d.version}`} value={`${d.id}:${d.version}`}>{d.name}</option>)}</select></label>
      {area ? <><p>Cilindro de 60 × 6 m, incluindo aliados. O servidor determina os alvos na cena real, inclusive os não percebidos. Informe um ponto na direção desejada.</p>{!spatial && <p>Requer arena.</p>}<label>X (m)<input name="x" type="number" step="any" required /></label><label>Y (m)<input name="y" type="number" step="any" required /></label><label>Z (m)<input name="z" type="number" step="any" required /></label></> : <><label>Alvo<select name="target" required>{candidates.map(p => <option key={p.id} value={p.id}>{p.name}</option>)}</select></label>{gm ? <label>IDs de feridas do autor, na ordem aprovada (separados por vírgulas)<input name="drainParcels" /></label> : <fieldset><legend>Feridas curáveis — ordem escolhida</legend>
        {drainOptions.length === 0 && <p>Nenhuma parcela disponível. Se houver arbitragem pendente, consulte o mestre.</p>}
        {drainOptions.map((p, i) => <label key={p.id} className="checkbox"><input type="checkbox" checked={currentAllocation.includes(p.id)} onChange={ev => setAllocation(old => ev.target.checked ? [...old.filter(id => drainOptions.some(option => option.id === id)), p.id] : old.filter(id => id !== p.id))} />Ferida {i + 1}: {p.remaining} HP{currentAllocation.includes(p.id) ? ` · prioridade ${currentAllocation.indexOf(p.id) + 1}` : ''}</label>)}
        {currentAllocation.length > 0 && <button type="button" onClick={() => setAllocation([])}>Limpar ordem</button>}
      </fieldset>}<p>Se houver feridas curáveis, confirme a alocação antes do disparo. Drenagem de 50% da perda efetiva, limitada pelas parcelas escolhidas.</p></>}
      <label className="checkbox"><input type="checkbox" name="amplified" />Amplificar com DM04 (se disponível)</label>
      <button disabled={disabled || (area ? !spatial : candidates.length === 0 || !gm && drainOptions.length > 0 && currentAllocation.length === 0)}>Revisar variante</button>
    </fieldset>
  </form>;
}
