import { useState, type FormEvent, type ReactNode } from 'react';
import type { Command, Mesa } from './mesa';
import { cyberProblems } from './cyberRecipe';
import { act, amount, architectures, conditions, cyberCommand, latest, price, rarities, type CyberBody, type CyberModel, type CyberUnit, type Cybernetics } from './cybernetics';

type Send = (change: Record<string, unknown>, character?: string) => Promise<boolean>;
type Props = { mesa: Mesa; busy: boolean; command: (input: Command, revision?: number) => Promise<boolean> };
const field = (d: FormData, name: string) => String(d.get(name) ?? '').trim();
const number = (d: FormData, name: string) => Number(field(d, name).replace(',', '.'));
const Reason = () => <label>Motivo<input name="reason" required maxLength={1000} /></label>;

export function CyberneticsPanel({ mesa, busy, command }: Props) {
  const cyber = mesa.cybernetics, gm = mesa.isGameMaster;
  const send: Send = (change, character) => command({ action: cyberCommand, targetId: character, cyberChange: change }, gm ? mesa.revision! : mesa.characters.find(c => c.id === character)!.revision);
  const without = mesa.characters.filter(c => c.sheet && !cyber?.bodies.some(b => b.characterId === c.id));
  return <section aria-label="Cibernética"><h2>Cibernética</h2>
    {cyber?.bodies.map(body => <Body key={body.characterId} mesa={mesa} cyber={cyber} body={body} busy={busy} send={send} />)}
    {cyber && cyber.scanned.length > 0 && <article className="panel" aria-label="Sistemas escaneados"><h3>O que você já escaneou</h3><ul>{cyber.scanned.map(s => <li key={s.characterId}>{mesa.characters.find(c => c.id === s.characterId)?.name ?? 'Alvo'}: {s.system}{s.implants.length > 0 && `, com ${s.implants.map(i => i.slice(i.indexOf('|') + 1)).join(', ')}`}</li>)}</ul></article>}
    {gm && <Master cyber={cyber} without={without} busy={busy} send={send} />}
  </section>;
}

function Form({ label, button, busy, build, send, character, children }: { label: string; button: string; busy: boolean; build: (d: FormData) => Record<string, unknown>; send: Send; character?: string; children?: ReactNode }) {
  const submit = (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault(); const form = e.currentTarget, d = new FormData(form);
    void send({ characterId: character, reason: field(d, 'reason'), ...build(d) }, character).then(ok => { if (ok) form.reset(); });
  };
  return <form aria-label={label} onSubmit={submit}>{children}<Reason /><button disabled={busy}>{button}</button></form>;
}

function Unit({ unit, system }: { unit: CyberUnit; system?: boolean }) {
  return <li><strong>{unit.name}</strong> ({rarities[unit.rarity].toLowerCase()}{!system && `, ocupa ${amount(unit.integration)}`}){!unit.working && ' · desligado'}
    <br /><span className="muted">Estado: {unit.integrityBand}{unit.integrity !== undefined && ` (${amount(unit.integrity)} de ${amount(unit.maximumIntegrity ?? 0)})`}{unit.condition !== undefined && ` · ${conditions[unit.condition].toLowerCase()}`}{unit.manufacturer && ` · ${unit.manufacturer}`}{unit.provenance && ` · ${unit.provenance}`}</span>
    {unit.effects.length > 0 ? <><br />{unit.effects.join('; ')}</> : unit.description && <><br />{unit.description}</>}
    {unit.defects.length > 0 && <><br />Defeitos: {unit.defects.join(', ')}</>}</li>;
}

function Body({ mesa, cyber, body, busy, send }: { mesa: Mesa; cyber: Cybernetics; body: CyberBody; busy: boolean; send: Send }) {
  const character = mesa.characters.find(c => c.id === body.characterId), name = character?.name ?? 'Ficha', id = body.characterId;
  const fighting = mesa.encounters?.some(e => e.started && !e.ended && e.participants.some(p => p.characterId === id)) ?? false;
  return <article className="panel" aria-label={`Cibernética de ${name}`}><h3>{name}</h3>
    <dl><dt>Sistema</dt><dd>{body.system.name}, {architectures[body.architecture]}</dd><dt>Carga</dt><dd>{amount(body.charge)} de {amount(body.maximumCharge)}</dd><dt>Capacidade de integração</dt><dd>{amount(body.integrationUsed)} de {amount(body.integrationMaximum)}</dd>
      <dt>Maestria em Sistemas Operacionais</dt><dd>Rank {body.masteryRank}{body.costReduction > 0 && `, custo ${amount(body.costReduction * 100)}% menor`}{body.canPayWithEnergy && ', pode pagar com Energy'}</dd></dl>
    {body.blocked && <div role="note"><p>O sistema não responde a este corpo: {cyberProblems[body.blocked] ?? 'a ficha deixou de ser compatível'}. Nada foi removido, e volta a funcionar se a ficha voltar a ser compatível.</p>
      {body.blocked === 'cyber_origin_requires_gm' && !fighting && <Form label={`Autorizar cibernética de ${name}`} button="Autorizar nesta origem" busy={busy} send={send} character={id} build={() => ({ action: act.approveOrigin })} />}</div>}
    <ul><Unit unit={body.system} system />{body.implants.map(u => <Unit key={u.id} unit={u} />)}</ul>
    {body.effects.length > 0 && <p>Agora: {body.effects.join('; ')}</p>}
    {body.mind && <p>Mente: <strong>{body.mind.name}</strong>, {body.mind.contained ? 'contida' : 'independente'}. INT {amount(body.mind.intelligence)}, PRE {amount(body.mind.precision)}, VON {amount(body.mind.will)}. Integridade digital {amount(body.mind.integrity)} de {amount(body.mind.maximumIntegrity)}, carga própria {amount(body.mind.charge)} de {amount(body.mind.maximumCharge)}.{body.mind.personality && ` ${body.mind.personality}`}</p>}
    {body.options.length > 0 && <details><summary>Capacidades de {name}</summary><ul>{body.options.map(o => <li key={o.id}><strong>{o.name}</strong>: {price(o)}. {o.effect}</li>)}</ul></details>}
    {fighting ? <p className="muted">Em combate, ative pelo painel de combate. Cirurgia e ajustes esperam o fim.</p> : <>
      {(mesa.isGameMaster || character?.canControl) && body.options.some(o => !o.byMind) && <details><summary>Usar fora de combate</summary>
        <Form label={`Usar cibernética de ${name}`} button="Usar" busy={busy} send={send} character={id} build={d => ({ action: act.use, unitId: field(d, 'option').replace(/^(unit|hack):/, ''), payWithEnergy: d.has('energy') })}>
          <p className="muted">Cobra a carga inteira. O que acontece na cena é o mestre quem conta.</p>
          <label>Capacidade<select name="option">{body.options.filter(o => !o.byMind).map(o => <option key={o.id} value={o.id}>{o.name} ({amount(o.charge)} de carga)</option>)}</select></label>
          {body.canPayWithEnergy && <label className="checkbox"><input type="checkbox" name="energy" />Pagar com Energy</label>}</Form></details>}
      {mesa.isGameMaster && <Surgery cyber={cyber} body={body} name={name} busy={busy} send={send} />}</>}
  </article>;
}

const Instance = () => <><label>Condição<select name="condition">{conditions.map((c, i) => <option key={c} value={i}>{c}</option>)}</select></label>
  <label>Fabricante (opcional)<input name="manufacturer" maxLength={200} /></label><label>Procedência (opcional)<input name="provenance" maxLength={1000} /></label></>;
const instance = (d: FormData) => { const [modelId, modelVersion, rarity] = field(d, 'model').split('|'); return { modelId, modelVersion, rarity: Number(rarity), condition: number(d, 'condition'), manufacturer: field(d, 'manufacturer') || null, provenance: field(d, 'provenance') || null }; };
const Models = ({ models }: { models: CyberModel[] }) => <label>Modelo<select name="model" required>{latest(models).flatMap(m => m.rarities.map(r => <option key={`${m.id}|${r}`} value={`${m.id}|${m.version}|${r}`}>{m.name}, {rarities[r].toLowerCase()}{m.kind === 1 ? ` (ocupa ${amount(m.integration)})` : m.architecture !== undefined ? ` (${architectures[m.architecture]})` : ''}</option>))}</select></label>;

function Surgery({ cyber, body, name, busy, send }: { cyber: Cybernetics; body: CyberBody; name: string; busy: boolean; send: Send }) {
  const [unit, setUnit] = useState(body.system.id);
  const id = body.characterId, models = cyber.catalog?.models ?? [], defects = latest(cyber.catalog?.defects ?? []), units = [body.system, ...body.implants], chosen = units.find(u => u.id === unit) ?? body.system;
  const model = models.find(m => m.kind === 0 && m.name === body.system.name), fits = defects.filter(d => d.architecture === undefined || d.architecture === null || chosen.id === body.system.id && d.architecture === body.architecture);
  const own = defects.filter(d => chosen.defects.some(n => n.replace(' (oculto)', '') === d.name)), hacks = latest(cyber.catalog?.quickhacks ?? []).filter(h => h.verified);
  const pins = (d: FormData) => d.getAll('hack').map(String).map(v => { const [hack, version] = v.split('|'); return { id: hack, version }; });
  const common = { busy, send, character: id };
  return <details><summary>Cirurgia e ajustes de {name}</summary>
    <Form {...common} label={`Instalar implante em ${name}`} button="Instalar implante" build={d => ({ action: act.installImplant, ...instance(d) })}><Models models={models.filter(m => m.kind === 1)} /><Instance /></Form>
    <Form {...common} label={`Trocar sistema de ${name}`} button="Trocar sistema" build={d => ({ action: act.installSystem, ...instance(d), approveOrigin: d.has('origin') })}><p className="muted">A troca é recusada se os implantes atuais não couberem no sistema novo. A carga não completa.</p><Models models={models.filter(m => m.kind === 0)} /><Instance /><label className="checkbox"><input type="checkbox" name="origin" />Autorizo a origem desta ficha, se o catálogo não decidir sozinho</label></Form>
    <fieldset><legend>Peça instalada</legend><label>Peça<select value={chosen.id} onChange={e => setUnit(e.target.value)}>{units.map(u => <option key={u.id} value={u.id}>{u.name}</option>)}</select></label>
      {chosen.id !== body.system.id && <Form {...common} label={`Remover ${chosen.name}`} button="Remover implante" build={() => ({ action: act.removeImplant, unitId: chosen.id })} />}
      <Form key={`${chosen.id}:${chosen.integrity}`} {...common} label={`Integridade de ${chosen.name}`} button="Ajustar integridade" build={d => ({ action: act.setIntegrity, unitId: chosen.id, amount: number(d, 'amount') })}><label>Integridade atual<input name="amount" type="number" min="0" max={chosen.maximumIntegrity} step="any" defaultValue={chosen.integrity} required /></label></Form>
      {fits.length > 0 && <Form {...common} label={`Defeito em ${chosen.name}`} button="Registrar defeito" build={d => ({ action: act.addDefect, unitId: chosen.id, defectId: field(d, 'defect') })}><label>Defeito<select name="defect">{fits.map(d => <option key={d.id} value={d.id}>{d.name}: {d.description}</option>)}</select></label><p className="muted">Fica oculto para quem joga até você revelar.</p></Form>}
      {own.length > 0 && <Form {...common} label={`Defeitos de ${chosen.name}`} button="Aplicar" build={d => ({ action: Number(field(d, 'way')), unitId: chosen.id, defectId: field(d, 'defect') })}><label>Defeito existente<select name="defect">{own.map(d => <option key={d.id} value={d.id}>{d.name}</option>)}</select></label><label>O que fazer<select name="way"><option value={act.revealDefect}>Revelar a quem joga</option><option value={act.removeDefect}>Reparar</option></select></label></Form>}</fieldset>
    <Form key={body.charge} {...common} label={`Carga de ${name}`} button="Ajustar carga" build={d => ({ action: act.setCharge, amount: number(d, 'amount') })}><label>Carga atual<input name="amount" type="number" min="0" max={body.maximumCharge} step="any" defaultValue={body.charge} required /></label></Form>
    {body.architecture === 4 && hacks.length > 0 && <Form {...common} label={`Biblioteca de ${name}`} button="Gravar biblioteca" build={d => ({ action: act.learn, quickhacks: pins(d) })}><p className="muted">Substitui o que foi sorteado na instalação. Use só para exceção do mestre.</p><Hacks hacks={hacks} chosen={body.options.map(o => o.id.slice(5))} /></Form>}
    {model?.mind && <Form key={`mind:${body.mind?.name}`} {...common} label={`Mente de ${name}`} button="Gravar mente" build={d => { const integrity = number(d, 'integrity'), charge = number(d, 'charge'); return { action: act.setMind, mind: { name: field(d, 'mind'), contained: d.has('contained'), mayAttack: d.has('attack'), intelligence: number(d, 'int'), precision: number(d, 'pre'), will: number(d, 'will'), integrity, maximumIntegrity: integrity, charge, maximumCharge: charge, personality: field(d, 'personality'), quickhacks: pins(d) } }; }}>
      <p className="muted">Ficha própria, à parte do corpo. A mente paga da carga dela e tem uma ação e uma reação digitais. Mente contida nunca executa operação letal ou proibida.</p>
      <label>Nome<input name="mind" required maxLength={100} defaultValue={body.mind?.name} /></label>
      <div className="sheet-grid">{([['int', 'Inteligência', body.mind?.intelligence], ['pre', 'Precisão', body.mind?.precision], ['will', 'Vontade', body.mind?.will], ['integrity', 'Integridade digital', body.mind?.maximumIntegrity], ['charge', 'Carga própria', body.mind?.maximumCharge]] as const).map(([key, label, value]) => <label key={key}>{label}<input name={key} type="number" min="0" step="any" required defaultValue={value} /></label>)}</div>
      <label>Personalidade<textarea name="personality" maxLength={2000} defaultValue={body.mind?.personality} /></label><label className="checkbox"><input type="checkbox" name="contained" defaultChecked={body.mind?.contained ?? true} />Contida</label><label className="checkbox"><input type="checkbox" name="attack" defaultChecked={body.mind?.mayAttack} />Autorizada a operações ofensivas</label>
      {hacks.length > 0 && <Hacks hacks={hacks} chosen={(body.mind?.quickhacks ?? []).map(p => p.id)} />}</Form>}
  </details>;
}
const Hacks = ({ hacks, chosen }: { hacks: { id: string; version: string; name: string; tier: number; charge: number; description: string }[]; chosen: string[] }) => <details><summary>Operações</summary>{hacks.map(h => <label className="checkbox" key={h.id} title={h.description}><input type="checkbox" name="hack" value={`${h.id}|${h.version}`} defaultChecked={chosen.includes(h.id)} />{h.name} ({rarities[h.tier].toLowerCase()}, {amount(h.charge)})</label>)}</details>;

function Master({ cyber, without, busy, send }: { cyber: Cybernetics | null | undefined; without: Mesa['characters']; busy: boolean; send: Send }) {
  const [draft, setDraft] = useState(''), [error, setError] = useState(''), [target, setTarget] = useState('');
  const models = cyber?.catalog?.models ?? [], character = without.find(c => c.id === target)?.id ?? without[0]?.id, settings = cyber?.settings;
  return <article className="panel" aria-label="Cibernética do mestre"><h3>Mestre</h3>
    {models.length > 0 && character && <Form label="Instalar primeiro sistema" button="Instalar sistema" busy={busy} send={send} character={character} build={d => ({ action: act.installSystem, ...instance(d), approveOrigin: d.has('origin') })}>
      <p className="muted">Sem sistema operacional não há implante. A primeira instalação não tem volta na história; trocar de sistema depois, tem.</p>
      <label>Ficha<select value={character} onChange={e => setTarget(e.target.value)}>{without.map(c => <option key={c.id} value={c.id}>{c.name}</option>)}</select></label><Models models={models.filter(m => m.kind === 0)} /><Instance />
      <label className="checkbox"><input type="checkbox" name="origin" />Autorizo a origem desta ficha, se o catálogo não decidir sozinho</label></Form>}
    <details open={!models.length}><summary>Importar catálogo cibernético</summary><p>{models.length} modelos, {cyber?.catalog?.defects?.length ?? 0} defeitos e {cyber?.catalog?.quickhacks?.length ?? 0} operações nesta campanha. Revisão publicada nunca muda: para corrigir, importe outra versão.</p>
      <label>Arquivo do catálogo (JSON)<input type="file" accept="application/json,.json" onChange={e => { const file = e.target.files?.[0]; if (file) void file.text().then(setDraft); }} /></label>
      <form aria-label="Importar catálogo cibernético" onSubmit={e => { e.preventDefault(); setError(''); const d = new FormData(e.currentTarget); try { void send({ action: act.import, reason: field(d, 'reason'), catalog: JSON.parse(draft) as unknown }).then(ok => { if (ok) setDraft(''); }); } catch { setError('Confira o JSON do catálogo.'); } }}>
        <label>Conteúdo<textarea value={draft} onChange={e => setDraft(e.target.value)} rows={6} required /></label><Reason /><button disabled={busy}>Importar</button></form>{error && <p role="alert" className="error">{error}</p>}</details>
    {settings && <details><summary>Calibrar números</summary><Form key={JSON.stringify(settings)} label="Calibrar cibernética" button="Gravar" busy={busy} send={send} build={d => ({ action: act.configure, settings: { energyPerCharge: number(d, 'energy'), recoveryPerMinute: number(d, 'recovery') / 100, ...(settings.masteryReduction ? { masteryReduction: settings.masteryReduction } : {}) } })}>
      <label>Energy por ponto de carga<input name="energy" type="number" min="1" step="any" defaultValue={settings.energyPerCharge} required /></label><label>Recuperação por minuto fora de combate (% do máximo)<input name="recovery" type="number" min="0" max="100" step="any" defaultValue={settings.recoveryPerMinute * 100} required /></label></Form></details>}
  </article>;
}
