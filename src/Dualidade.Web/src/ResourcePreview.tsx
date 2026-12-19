import { useRef, useState } from 'react';
import { api } from './api';
import { Confirmation } from './components';
import type { Command, Mesa } from './mesa';
export function useResourcePreview(mesa: Mesa, target: string | undefined, command: (input: Command, revision?: number) => Promise<boolean>, busy: boolean) {
  const [error, setError] = useState(''); const [loading, setLoading] = useState(false);
  const [draft, setDraft] = useState<{ input: Command; revision: number; next: Mesa } | null>(null);
  const focus = useRef<HTMLButtonElement | null>(null);
  async function prepare(change: Record<string, unknown>, trigger?: HTMLButtonElement | null, targetOverride?: string) {
    if (trigger) focus.current = trigger; setLoading(true); setError('');
    const revision = mesa.isGameMaster ? mesa.revision! : mesa.characters.find(c => c.id === target)!.revision;
    const input = { action: 18, targetId: targetOverride ?? target, resourceChange: change };
    try { setDraft({ input, revision, next: await api<Mesa>(`/api/campaigns/${mesa.id}/resource-preview`, { ...input, expectedRevision: revision, commandId: crypto.randomUUID() }) }); }
    catch (e) { setError(e instanceof Error ? e.message : 'Não foi possível validar os recursos.'); } finally { setLoading(false); }
  }
  const activeTarget = draft?.input.targetId ?? target;
  const old = mesa.characters.find(c => c.id === activeTarget)?.sheet; const next = draft?.next.characters.find(c => c.id === activeTarget)?.sheet;
  const lastRest = [10, 11, 14].includes(Number(draft?.input.resourceChange?.action)) ? draft?.next.timeline?.rests.at(-1) : undefined;
  const modal = draft && <Confirmation title="Confirmar recursos e tempo?" confirmLabel="Confirmar recursos" pending={busy} returnFocusTo={focus} onClose={() => setDraft(null)} onConfirm={() => {
    void command(draft.input, draft.revision).then(ok => { if (ok) setDraft(null); else setError('Não foi possível confirmar. Verifique a revisão e o acesso; em falha de rede, repetir aqui preserva o mesmo comando.'); });
  }}><p>A prévia não cobra, cura ou sorteia dados. A confirmação revalidará o estado no servidor.</p>{error && <p role="alert" className="error">{error}</p>}
    <dl><dt>Tempo da campanha (segundos)</dt><dd>{mesa.timeline?.seconds ?? 0} → {draft.next.timeline?.seconds ?? 0}</dd>
      {activeTarget && <><dt>Saldo de Energy</dt><dd>{old?.currentEnergy ?? 'não informado'} → {next?.currentEnergy ?? 'não informado'}</dd><dt>HP atual</dt><dd>{old?.currentHp ?? 'não informado'} → {next?.currentHp ?? 'não informado'}</dd><dt>HP máximo</dt><dd>{old?.hpMaximum ?? "—"} → {next?.hpMaximum ?? "—"}</dd><dt>Estado de saúde</dt><dd>{['Não informado', 'Vivo', 'Moribundo', 'Morto'][old?.resources?.life ?? 0]} → {['Não informado', 'Vivo', 'Moribundo', 'Morto'][next?.resources?.life ?? 0]}</dd><dt>Reserva / limite</dt><dd>{next?.resources?.reserve ?? '—'} / {next?.resources?.limit ?? '—'}</dd></>}
    </dl>
    {!target && lastRest && <ul>{lastRest.results.map(r => <li key={r.characterId}>{draft.next.characters.find(c => c.id === r.characterId)?.name}: saldo {r.beforeEnergy} → {r.afterEnergy}; HP {r.beforeHp ?? 'não informado'} → {r.afterHp ?? 'não informado'}{r.usesPending && ' · usos aguardam autorização individual'}{r.uses?.map(u => <p key={u.id}>{u.name}: {u.before ?? '—'} → {u.after ?? '—'}</p>)}</li>)}</ul>}
    {draft.next.timeline?.private && <p>Efeitos temporais pendentes: {draft.next.timeline.private.effects.length}.</p>}
    {!activeTarget && !lastRest && <ul>{draft.next.characters.filter(c => { const before = mesa.characters.find(old => old.id === c.id)?.sheet; return c.sheet?.currentEnergy !== before?.currentEnergy || c.sheet?.currentHp !== before?.currentHp; }).map(c => <li key={c.id}>{c.name}: saldo {mesa.characters.find(old => old.id === c.id)?.sheet?.currentEnergy ?? '—'} → {c.sheet?.currentEnergy ?? '—'}; HP {mesa.characters.find(old => old.id === c.id)?.sheet?.currentHp ?? '—'} → {c.sheet?.currentHp ?? '—'}</li>)}</ul>}
    {draft.next.timeline?.private?.decision && <p className="error">O avanço será pausado em {draft.next.timeline.private.decision.at}s para decisão do mestre. Nenhuma fronteira posterior será processada.</p>}
  </Confirmation>;
  return { prepare, modal, error, setError, loading };
}
