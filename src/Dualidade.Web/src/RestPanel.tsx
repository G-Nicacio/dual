import { useEffect, useRef, useState } from 'react';
import type { Character, Command, Mesa } from './mesa';
import type { RestRecord } from './resources';
import { useResourcePreview } from './ResourcePreview';
type Row = { included: boolean; sleep: string; meditation: string; repose: string; watch: string; everyday: string; multiplier: string;
  watchAs: string; eligibility: string; interrupted: boolean; renewal: boolean; conditions: string; food: string; accommodation: string; approval: string };
function defaults(hours: string): Row { return { included: false, sleep: hours, meditation: '0', repose: '0', watch: '0', everyday: '0', multiplier: '1', watchAs: '', eligibility: '0', interrupted: false, renewal: false, conditions: '', food: '', accommodation: '', approval: '' }; }
const status = ['Em andamento', 'Pausado para decisão', 'Concluído', 'Cancelado'];
// 76: talento que dobra a recuperação nos primeiros minutos de meditação. O servidor confere aprovação e uso restante.
function renews(mesa: Mesa, character: Character) { return character.sheet?.talents.some(own => mesa.talentCatalog?.find(t => t.id === own.definitionId)?.effects?.some(e => e.kind === 76)) === true; }
export function RestPanel({ mesa, busy, command }: { mesa: Mesa; busy: boolean; command: (input: Command, revision?: number) => Promise<boolean> }) {
  const [hours, setHours] = useState('8'); const [activity, setActivity] = useState('sleep'); const [rows, setRows] = useState<Record<string, Row>>({});
  const preview = useResourcePreview(mesa, undefined, command, busy); const disabled = busy || preview.loading;
  const candidates = mesa.characters.filter(c => c.sheet?.resources); const timeline = mesa.timeline;
  function row(id: string) { return rows[id] ?? defaults(hours); }
  function update(id: string, key: keyof Row, value: string | boolean) { setRows(old => ({ ...old, [id]: { ...(old[id] ?? defaults(hours)), [key]: value } })); }
  return <section className="panel" aria-label="Tempo e descanso"><h2>Tempo e descanso</h2><p>Relógio da campanha: <strong>{timeline?.seconds ?? 0} segundos</strong>. Rodada global: 10 segundos; turno próprio não avança o relógio sozinho.</p>
    {preview.error && !preview.modal && <p role="alert" className="error">{preview.error}</p>}
    <form onSubmit={event => { event.preventDefault(); const d = new FormData(event.currentTarget); void preview.prepare({ action: 9, seconds: Number(d.get('seconds')), reason: String(d.get('reason')) }, event.currentTarget.querySelector('button')); }}>
      <label>Avanço narrativo em segundos<input name="seconds" type="number" min="0.001" step="any" required /></label><label>Motivo do avanço<input name="reason" required maxLength={1000} /></label><button disabled={disabled}>Prévia do avanço de tempo</button><p className="muted">Avanço simples não presume repouso nem recuperação. Use o descanso para declarar as atividades individuais.</p>
    </form>
    {timeline?.private?.decision && <div className="error"><h3>Decisão temporal pendente</h3><p>Fronteira: {timeline.private.decision.at}s. Motivo: {timeline.private.decision.reason}. O avanço posterior está parado.</p><div className="actions"><button disabled={disabled} onClick={e => void preview.prepare({ action: 13, approve: true, reason: 'Mestre autoriza explicitamente a fronteira pendente' }, e.currentTarget)}>Prévia: autorizar fronteira</button><button disabled={disabled} onClick={e => void preview.prepare({ action: 13, approve: false, reason: 'Mestre encerra o efeito na fronteira pendente' }, e.currentTarget)}>Prévia: encerrar efeito pendente</button></div></div>}
    {timeline?.rests.filter(r => r.status === 0 || r.status === 1).map(r => <div key={r.restId}><p>Descanso: {status[r.status]} · destino {r.targetEnd}s.</p><button disabled={disabled || !!timeline.private?.decision} onClick={e => void preview.prepare({ action: 11, restId: r.restId, reason: 'Mestre retoma o plano original do descanso' }, e.currentTarget)}>Prévia: retomar descanso</button><button disabled={disabled} onClick={e => void preview.prepare({ action: 12, restId: r.restId, reason: 'Mestre encerra o descanso sem restaurar usos' }, e.currentTarget)}>Prévia: cancelar descanso</button></div>)}
    <details open><summary>Planejar descanso do grupo</summary><p>Escolha cada participante. Os intervalos seguem a ordem sono → meditação → repouso → vigília → cotidiano; devem somar a duração comum, sem atividades simultâneas. Copiar padrão não decide elegibilidade dos usos. Os 10 primeiros minutos de meditação são para entrar nela e rendem como repouso.</p>
      <div className="sheet-grid"><label>Duração comum em horas<input type="number" min="0.001" step="any" value={hours} onChange={e => setHours(e.target.value)} /></label><label>Atividade padrão<select value={activity} onChange={e => setActivity(e.target.value)}><option value="sleep">Sono</option><option value="meditation">Meditação</option><option value="repose">Repouso</option><option value="everyday">Cotidiano</option></select></label></div>
      <button type="button" onClick={() => setRows(old => Object.fromEntries(candidates.map(c => { const r = old[c.id] ?? defaults(hours); return [c.id, r.included ? { ...r, sleep: '0', meditation: '0', repose: '0', watch: '0', everyday: '0', [activity]: hours } : r]; })))}>Copiar padrão aos selecionados</button>
      <form onSubmit={event => {
        event.preventDefault(); const d = new FormData(event.currentTarget); const duration = Number(hours) * 3600;
        try {
          if (!Number.isFinite(duration) || duration <= 0) throw new Error('Duração inválida');
          const participants = candidates.filter(c => row(c.id).included).map(c => {
            const r = row(c.id); let start = 0; const activities: { startOffset: number; endOffset: number; activity: number; watchAs: number | null }[] = [];
            for (const [key, kind] of [['sleep', 4], ['meditation', 3], ['repose', 2], ['watch', 5], ['everyday', 1]] as const) {
              const seconds = Number(r[key]) * 3600; if (!Number.isFinite(seconds) || seconds < 0) throw new Error('Intervalo inválido');
              if (seconds > 0) { activities.push({ startOffset: start, endOffset: start + seconds, activity: kind, watchAs: kind === 5 && r.watchAs !== '' ? Number(r.watchAs) : null }); start += seconds; }
            }
            return { characterId: c.id, activities, recoveryMultiplier: Number(r.multiplier), eligibility: Number(r.eligibility), interrupted: r.interrupted, ...(r.renewal ? { renewal: true } : {}), conditions: r.conditions, food: r.food, accommodation: r.accommodation, approvalReason: r.approval };
          });
          void preview.prepare({ action: 10, rest: { durationSeconds: duration, participants }, reason: String(d.get('reason')) }, event.currentTarget.querySelector('button'));
        } catch { preview.setError('Confira duração e intervalos finitos antes de gerar a prévia.'); }
      }}>
        {candidates.map(c => { const r = row(c.id); return <fieldset key={c.id}><legend>{c.name}</legend><label className="checkbox"><input type="checkbox" checked={r.included} onChange={e => update(c.id, 'included', e.target.checked)} />Incluir {c.name}</label>{r.included && <>
          <div className="sheet-grid">{(['sleep', 'meditation', 'repose', 'watch', 'everyday'] as const).map((key, i) => <label key={key}>{['Sono', 'Meditação', 'Repouso', 'Vigília', 'Cotidiano'][i]} (horas)<input type="number" min="0" step="any" value={r[key]} onChange={e => update(c.id, key, e.target.value)} required /></label>)}</div>
          <label>Classificação explícita da vigília<select value={r.watchAs} onChange={e => update(c.id, 'watchAs', e.target.value)} required={Number(r.watch) > 0}><option value="">Mestre precisa decidir</option><option value="0">Combate / sem recuperação</option><option value="1">Cotidiano</option><option value="2">Repouso confirmado</option></select></label>
          <label>Modificador manual de recuperação<input type="number" min="0" step="any" value={r.multiplier} onChange={e => update(c.id, 'multiplier', e.target.value)} required /></label>
          <label>Condições do local<input value={r.conditions} onChange={e => update(c.id, 'conditions', e.target.value)} maxLength={1000} /></label><label>Alimentação<input value={r.food} onChange={e => update(c.id, 'food', e.target.value)} maxLength={1000} /></label><label>Acomodação<input value={r.accommodation} onChange={e => update(c.id, 'accommodation', e.target.value)} maxLength={1000} /></label>
          <label className="checkbox"><input type="checkbox" checked={r.interrupted} onChange={e => update(c.id, 'interrupted', e.target.checked)} />Descanso interrompido</label>
          {renews(mesa, c) && <label className="checkbox"><input type="checkbox" checked={r.renewal} onChange={e => update(c.id, 'renewal', e.target.checked)} />Usar o talento que dobra os primeiros minutos de meditação</label>}
          <label>Autorização individual dos usos<select value={r.eligibility} onChange={e => update(c.id, 'eligibility', e.target.value)}><option value="0">Pendente de decisão</option><option value="1">Não restaurar usos</option><option value="2">Curto autorizado (mínimo 1h)</option><option value="3">Longo autorizado (mínimo 8h)</option></select></label>
          <label>Motivo da elegibilidade individual<input value={r.approval} onChange={e => update(c.id, 'approval', e.target.value)} required={Number(r.eligibility) > 1} maxLength={1000} /></label>
        </>}</fieldset>; })}
        {candidates.length === 0 && <p>Inicialize recursos das fichas para planejar recuperação.</p>}
        <label>Motivo / contexto do descanso<input name="reason" required maxLength={1000} /></label><button disabled={disabled}>Prévia do descanso do grupo</button>
      </form></details>
    {timeline?.private?.effects.map(e => <p key={e.id}>Efeito {e.id} · {mesa.characters.find(c => c.id === e.characterId)?.name} · {e.expiresAt == null ? "sem expiração automática" : `expiração ${e.expiresAt}s`} <button disabled={disabled} onClick={event => void preview.prepare({ action: 8, effectId: e.id, reason: 'Mestre encerra duração explicitamente' }, event.currentTarget, e.characterId)}>Prévia: encerrar duração</button></p>)}
    {timeline?.rests.filter(r => r.status === 2).map(r => <details key={r.restId}><summary>Autorizações pendentes do descanso em {r.targetEnd}s</summary>{r.results.filter(p => p.usesPending).map(p => <form key={p.characterId} onSubmit={event => {
      event.preventDefault(); const d = new FormData(event.currentTarget); void preview.prepare({ action: 14, restId: r.restId, approvals: [{ characterId: p.characterId, eligibility: Number(d.get('eligibility')), reason: String(d.get('approval')) }], reason: 'Mestre decide elegibilidade individual após descanso' }, event.currentTarget.querySelector('button'));
    }}><h4>{mesa.characters.find(c => c.id === p.characterId)?.name}</h4><label>Decisão<select name="eligibility"><option value="1">Sem restauração de usos</option><option value="2">Curto autorizado</option><option value="3">Longo autorizado</option></select></label><label>Motivo da decisão<input name="approval" required maxLength={1000} /></label><button disabled={disabled}>Prévia da autorização individual</button></form>)}</details>)}
    {preview.modal}
  </section>;
}
function Results({ record, mesa }: { record: RestRecord; mesa: Mesa }) {
  return <><p>{status[record.status]} · início {record.start}s · fim previsto {record.targetEnd}s.</p><ul>{record.results.map(r => <li key={r.characterId}><strong>{mesa.characters.find(c => c.id === r.characterId)?.name ?? 'Participante autorizado'}</strong><p>Energy: {r.beforeEnergy} → {r.afterEnergy}. HP: {r.beforeHp ?? 'não informado'} → {r.afterHp ?? 'não informado'}.</p>{r.uses?.map(u => <p key={u.id}>{u.name}: {u.before ?? '—'} → {u.after ?? '—'}</p>)}<p>{r.usesPending ? 'Usos aguardam autorização individual do mestre.' : 'Elegibilidade dos usos registrada pelo mestre.'}</p></li>)}</ul><p>Reabrir este resultado não reaplica recuperação.</p></>;
}
function RestPopup({ record, mesa, close }: { record: RestRecord; mesa: Mesa; close: () => void }) {
  const ref = useRef<HTMLDialogElement>(null);
  useEffect(() => { const previous = document.activeElement as HTMLElement | null; const dialog = ref.current!; dialog.showModal(); return () => { dialog.close(); previous?.focus(); }; }, []);
  return <dialog ref={ref} aria-labelledby="rest-completed-title" onCancel={e => { e.preventDefault(); close(); }}><h2 id="rest-completed-title">DESCANSO CONCLUÍDO!</h2><Results record={record} mesa={mesa} /><button autoFocus onClick={close}>Fechar resultado</button></dialog>;
}
export function RestResults({ mesa, busy }: { mesa: Mesa; busy: boolean }) {
  const records = mesa.timeline?.rests ?? []; const latest = records.filter(r => r.status === 2).at(-1);
  const seen = useRef<string | null>(null); const [open, setOpen] = useState<RestRecord | null>(null);
  const authorizedOpen = open && records.find(r => r.restId === open.restId);
  useEffect(() => { if (!busy && latest && seen.current !== latest.restId) { seen.current = latest.restId; setOpen(latest); } }, [busy, latest]);
  return <>{records.length > 0 && <details className="help"><summary>Seus resultados de descanso</summary>{records.map(r => <article key={r.restId}><Results record={r} mesa={mesa} />{r.status === 2 && <button onClick={() => setOpen(r)}>Reabrir resultado de {r.targetEnd}s</button>}</article>)}</details>}{authorizedOpen && <RestPopup record={authorizedOpen} mesa={mesa} close={() => setOpen(null)} />}</>;
}
