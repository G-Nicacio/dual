import { useState, type FormEvent, type ReactNode } from 'react';
import { talentKind } from './combat';
import { hasTalent, type Command, type Mesa } from './mesa';
import { castingText, infernalFactors, isOpen, ritualAct, ritualCommand, ritualPrice, ritualStatus, wholeEnergy, type RitualCasting, type RitualDefinition } from './rituals';

type Send = (change: Record<string, unknown>, character?: string) => Promise<boolean>;
type Built = Record<string, unknown> | string;
const field = (d: FormData, name: string) => String(d.get(name) ?? '').trim();

// O texto que `build` devolve no lugar do pedido é o problema a mostrar, e nada é enviado.
function Form({ label, button, busy, build, send, character, children }: { label: string; button: string; busy: boolean; build: (d: FormData) => Built; send: Send; character?: string; children?: ReactNode }) {
  const [error, setError] = useState('');
  const submit = (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault(); const form = e.currentTarget, change = build(new FormData(form));
    if (typeof change === 'string') { setError(change); return; }
    setError(''); void send({ characterId: character, ...change }, character).then(ok => { if (ok) form.reset(); });
  };
  return <form aria-label={label} onSubmit={submit}>{children}{error && <p role="alert" className="error">{error}</p>}<button disabled={busy}>{button}</button></form>;
}

// O efeito do ritual é sempre do mestre. A tela cuida de quem sabe, do tempo, da Energy em etapas e do registro.
export function RitualsPanel({ mesa, busy, command }: { mesa: Mesa; busy: boolean; command: (input: Command, revision?: number) => Promise<boolean> }) {
  const gm = mesa.isGameMaster, rituals = mesa.rituals, definitions = rituals?.definitions ?? [], known = rituals?.known ?? [], castings = rituals?.castings ?? [];
  const waiting = busy || (mesa.table?.paused === true && !gm), name = (id: string) => mesa.characters.find(c => c.id === id)?.name ?? 'Participante';
  const send: Send = (change, character) => command({ action: ritualCommand, targetId: character, ritualChange: change }, gm ? mesa.revision! : mesa.characters.find(c => c.id === character)!.revision);
  const open = castings.filter(isOpen), closed = castings.filter(c => !isOpen(c)).reverse(), casters = mesa.characters.filter(c => c.canControl && c.sheet && known.some(k => k.characterId === c.id) && !open.some(r => r.characterId === c.id));
  return <section aria-label="Rituais"><h2>Rituais</h2>
    {open.map(c => <Casting key={c.id} casting={c} mesa={mesa} busy={waiting} send={send} name={name} />)}
    {casters.length > 0 && <Propose mesa={mesa} casters={casters} definitions={definitions} busy={waiting} send={send} />}
    {definitions.length > 0 && <article className="panel" aria-label="Grimório"><h3>Grimório</h3>{definitions.map(d => <details key={d.id}><summary>{d.name}{d.translation && ` (${d.translation})`}</summary><Details definition={d} />
      <p>Quem sabe: {known.filter(k => k.ritualId === d.id).map(k => name(k.characterId)).join(', ') || 'ninguém ainda'}.</p></details>)}</article>}
    {closed.length > 0 && <details className="panel"><summary>Rituais encerrados ({closed.length})</summary><ul>{closed.map(c => <li key={c.id}><strong>{c.name}</strong>, {ritualStatus[c.status].toLowerCase()}. {castingText(c, name).join(' ')}</li>)}</ul></details>}
    {gm && <Master mesa={mesa} definitions={definitions} busy={busy} send={send} />}
  </section>;
}

function Details({ definition: d }: { definition: RitualDefinition }) {
  return <><p className="multiline">{d.description}</p><p>{ritualPrice({ ...d, cost: d.energy })}{d.transferShare !== undefined && `, e chegam ${d.transferShare * 100}% da Energy transferida`}.</p>
    <dl><dt>Essenciais</dt><dd>{d.essentials.join('; ') || 'nenhum'}</dd><dt>Auxiliares</dt><dd>{d.auxiliaries.join('; ') || 'nenhum'}</dd><dt>Substitutos aceitos</dt><dd>{d.substitutes.join('; ') || 'nenhum'}</dd></dl>{d.limits && <p>Limites: {d.limits}</p>}</>;
}

function Propose({ mesa, casters, definitions, busy, send }: { mesa: Mesa; casters: Mesa['characters']; definitions: RitualDefinition[]; busy: boolean; send: Send }) {
  const [who, setWho] = useState(''), [ritual, setRitual] = useState('');
  const actor = casters.find(c => c.id === who) ?? casters[0], own = definitions.filter(d => mesa.rituals?.known?.some(k => k.characterId === actor.id && k.ritualId === d.id)), chosen = own.find(d => d.id === ritual) ?? own[0];
  if (!chosen) return null;
  const transfers = chosen.transferShare !== undefined, swaps = hasTalent(mesa, actor.id, talentKind.ritualSubstitution) && chosen.auxiliaries.length > 0;
  return <article className="panel" aria-label="Novo ritual"><h3>Começar um ritual</h3>
    <label>Quem conduz<select value={actor.id} onChange={e => setWho(e.target.value)}>{casters.map(c => <option key={c.id} value={c.id}>{c.name}</option>)}</select></label>
    <label>Ritual<select value={chosen.id} onChange={e => setRitual(e.target.value)}>{own.map(d => <option key={d.id} value={d.id}>{d.name}</option>)}</select></label>
    <Details definition={chosen} />
    <Form key={`${actor.id}:${chosen.id}`} label="Começar ritual" button="Pedir conferência do mestre" busy={busy} send={send} character={actor.id} build={d => {
      const amount = wholeEnergy(field(d, 'amount')), component = field(d, 'component'), replacement = field(d, 'replacement');
      if (transfers && !amount) return 'Informe a Energy que o doador entrega, em número inteiro.';
      if (transfers && field(d, 'donor') === field(d, 'receiver')) return 'Doador e receptor são pessoas diferentes.';
      if (component && !replacement) return 'Diga o que entra no lugar do componente.';
      return { action: ritualAct.propose, ritualId: chosen.id, factor: Number(field(d, 'factor')), ...(component ? { swap: { component, replacement } } : {}), ...(transfers ? { donorId: field(d, 'donor'), receiverId: field(d, 'receiver'), amount } : {}) };
    }}>
      <label>Ligação com o Inferno<select name="factor" defaultValue="2">{infernalFactors.map((label, i) => <option key={label} value={i}>{label}</option>)}</select></label>
      {transfers && <><label>Doador<select name="donor" defaultValue={actor.id}>{mesa.characters.map(c => <option key={c.id} value={c.id}>{c.name}</option>)}</select></label>
        <label>Receptor<select name="receiver" defaultValue={mesa.characters.find(c => c.id !== actor.id)?.id}>{mesa.characters.map(c => <option key={c.id} value={c.id}>{c.name}</option>)}</select></label><label>Energy entregue pelo doador<input name="amount" inputMode="numeric" /></label></>}
      {swaps && <><label>Trocar um auxiliar<select name="component"><option value="">Não trocar</option>{chosen.auxiliaries.map(a => <option key={a} value={a}>{a}</option>)}</select></label><label>O que entra no lugar<input name="replacement" maxLength={200} /></label></>}
    </Form></article>;
}

function Casting({ casting: c, mesa, busy, send, name }: { casting: RitualCasting; mesa: Mesa; busy: boolean; send: Send; name: (id: string) => string }) {
  const gm = mesa.isGameMaster, mine = mesa.characters.find(x => x.id === c.characterId)?.canControl ?? false, common = { busy, send, character: c.characterId }, base = { castingId: c.id };
  return <article className="panel" aria-label={`Ritual ${c.name}`}><h3>{c.name}</h3><p><strong>{ritualStatus[c.status]}</strong></p>{castingText(c, name).map(line => <p key={line}>{line}</p>)}
    {gm && <Form key={`review:${c.status}:${c.paid}`} {...common} label={`Conferir ${c.name}`} button={c.status === 0 ? 'Liberar execução' : 'Gravar conferência'} build={d => {
      const extra = field(d, 'extra'), amount = wholeEnergy(extra); if (extra && amount === null) return 'O investimento extra é um número inteiro.';
      return { action: ritualAct.review, ...base, ...(extra ? { amount } : {}), ...(field(d, 'flaw') ? { flaw: field(d, 'flaw') } : {}), ...(d.has('approve') ? { approve: true } : {}) };
    }}><p className="muted">Confira língua, recitação, desenho e componentes.</p>
      {c.paid === 0 && <label>Energy a mais pela escala do ritual (opcional)<input name="extra" inputMode="numeric" /></label>}
      <label>Erro no preparo (em branco, está tudo certo)<input name="flaw" maxLength={1000} defaultValue={c.flaw} /></label>{c.swap && <label className="checkbox"><input type="checkbox" name="approve" defaultChecked={c.swap.approved} />Aceito a troca de componente</label>}</Form>}
    {(gm || mine) && c.status === 1 && c.paid < c.cost && <Form key={`invest:${c.paid}`} {...common} label={`Investir em ${c.name}`} button="Investir Energy" build={d => { const amount = wholeEnergy(field(d, 'amount')); return amount ? { action: ritualAct.invest, ...base, amount } : 'Informe quanto investir, em número inteiro.'; }}>
      <label>Energy a investir agora<input name="amount" inputMode="numeric" defaultValue={c.cost - c.paid} /></label><p className="muted">Pode ser em etapas. O que já foi investido não volta.</p></Form>}
    {gm && <Form {...common} label={`Concluir ${c.name}`} button="Encerrar ritual" build={d => ({ action: ritualAct.finish, ...base, reason: field(d, 'reason'), ...(field(d, 'result') === 'yes' ? { approve: true } : {}) })}>
      <label>Resultado<select name="result"><option value="yes">Deu certo</option><option value="no">Falhou, sem efeito</option></select></label><label>O que aconteceu<input name="reason" required maxLength={1000} /></label></Form>}
    {(gm || mine) && <button disabled={busy} onClick={() => void send({ action: ritualAct.cancel, characterId: c.characterId, ...base }, c.characterId)}>Desistir do ritual</button>}
  </article>;
}

function Master({ mesa, definitions, busy, send }: { mesa: Mesa; definitions: RitualDefinition[]; busy: boolean; send: Send }) {
  const [draft, setDraft] = useState(''), [error, setError] = useState(''), sheets = mesa.characters.filter(c => c.sheet);
  return <article className="panel" aria-label="Rituais do mestre"><h3>Mestre</h3>
    {definitions.length > 0 && sheets.length > 0 && <form aria-label="Ensinar ritual" onSubmit={e => { e.preventDefault(); const d = new FormData(e.currentTarget), character = field(d, 'character'); void send({ action: Number(field(d, 'way')), characterId: character, ritualId: field(d, 'ritual') }, character); }}>
      <label>Personagem<select name="character">{sheets.map(c => <option key={c.id} value={c.id}>{c.name}</option>)}</select></label><label>Ritual do grimório<select name="ritual">{definitions.map(d => <option key={d.id} value={d.id}>{d.name}</option>)}</select></label>
      <label>O que fazer<select name="way"><option value={ritualAct.teach}>Ensinar</option><option value={ritualAct.forget}>Retirar o conhecimento</option></select></label><button disabled={busy}>Aplicar</button></form>}
    <details open={!definitions.length}><summary>Importar rituais</summary><p>{definitions.length} rituais nesta campanha. Importar de novo com o mesmo identificador corrige o ritual, sem mexer no que já começou.</p>
      <label>Arquivo de rituais (JSON)<input type="file" accept="application/json,.json" onChange={e => { const file = e.target.files?.[0]; if (file) void file.text().then(setDraft); }} /></label>
      <form aria-label="Importar rituais" onSubmit={e => { e.preventDefault(); setError(''); try { void send({ action: ritualAct.import, definitions: JSON.parse(draft) as unknown }).then(ok => { if (ok) setDraft(''); }); } catch { setError('Confira o JSON dos rituais.'); } }}>
        <label>Conteúdo dos rituais<textarea value={draft} onChange={e => setDraft(e.target.value)} rows={6} required /></label><button disabled={busy}>Importar rituais</button></form>{error && <p role="alert" className="error">{error}</p>}</details>
  </article>;
}
