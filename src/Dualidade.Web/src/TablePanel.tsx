import { useEffect, useRef, useState } from 'react';
import { Gauge } from './Brand';
import { api } from './api';
import { Confirmation, Help } from './components';
import { CombatPanel } from './CombatPanel';
import { ArenaPanel } from './ArenaPanel';
import { ChecksPanel } from './ChecksPanel';
import type { Mesa, Command } from './mesa';
type Props = { mesa: Mesa; busy: boolean; command: (input: Command, revision?: number) => Promise<boolean> };
type Preview = { summary: string; approval: string; changes: string[]; dependentActions: string[] };
type Checkpoint = { revision: number; action: string; at: string };

export function TablePanel({ mesa, busy, command, navigate }: Props & { navigate: (tab: string, character?: string) => void }) {
  const e = mesa.encounters?.find(e => !e.ended);
  return <section aria-label="Mesa de jogo"><h2>Mesa de jogo</h2><Help topic="table" />
    <p className="table-status">{mesa.table?.paused ? 'Mesa pausada · ações voluntárias suspensas' : 'Mesa em andamento'} · Tempo de jogo: {mesa.timeline?.seconds ?? 0} s</p>
    <div className="cards gallery" aria-label="Recursos sob seu controle">{mesa.characters.filter(c => c.canControl && c.sheet).map(c => {
      const p = e?.participants.find(p => p.characterId === c.id); const turn = e?.turn?.characterId === c.id ? e.turn : null;
      return <article className="panel" key={c.id}><h3>{c.name}</h3><p>HP {c.sheet!.currentHp ?? 'não registrado'} / {c.sheet!.hpMaximum} · Energy {c.sheet!.currentEnergy ?? 'não registrado'}<Gauge value={c.sheet!.currentHp} maximum={c.sheet!.hpMaximum} /></p>
        <p>{turn ? `Principal: ${turn.mainAvailable ? 'disponível' : 'usada'} · Bônus: ${turn.bonusAvailable ? 'disponível' : 'usado'} · Movimento: ${turn.movementRemaining} m` : 'Aguardando turno'}{p?.reactionsRemaining != null && ` · Reações: ${p.reactionsRemaining}`}{p?.initiative != null && ` · Iniciativa: ${p.initiative}`}</p>
        <p>Condições conhecidas: {p?.conditions?.map(c => `${c.definitionId} (${c.remaining})`).join(', ') || 'nenhuma informada'}</p>
        <p>Inventário: {mesa.assets?.items.filter(i => i.ownerCharacterId === c.id).map(i => `${i.name} ×${i.quantity}`).join(', ') || 'nenhum item disponível'}</p>
        <div className="actions"><button onClick={() => navigate('Fichas', c.id)}>Consultar ficha de {c.name}</button><button onClick={() => navigate('Inventário e catálogos')}>Abrir inventário de {c.name}</button></div>
      </article>;
    })}</div>
    <details className="help"><summary>Manifestações autorizadas e ajuda</summary><p>Execução canônica permanece nas fases correspondentes. Use o registro manual aprovado pelo mestre.</p><ul>{mesa.assets?.definitions.map(d => <li key={`${d.id}:${d.version}`}>{d.name} · {d.version} · {d.publicDescription}</li>)}</ul><button onClick={() => navigate('Ajuda')}>Abrir ajuda disponível</button></details>
    {mesa.isGameMaster && <TableControls mesa={mesa} busy={busy} command={command} />}
    {mesa.arena?.mapId && <ArenaPanel mesa={mesa} busy={busy} command={command} />}
    {(!mesa.arena?.mapId || !(e?.reaction || e?.divineMaintenance || e?.anatomyProtection || e?.damageReroll)) && <CombatPanel mesa={mesa} busy={busy} command={command} />}
    <ChecksPanel mesa={mesa} busy={busy} command={command} />
    {mesa.isGameMaster && <div className="actions"><button onClick={() => navigate('Tempo e descanso')}>Preparar descanso coletivo</button><button onClick={() => navigate('Administração')}>Conhecimento e participantes</button><button onClick={() => navigate('Inventário e catálogos')}>Itens, consentimento e manifestações manuais</button></div>}
  </section>;
}

function TableControls({ mesa, busy, command }: Props) {
  const [reason, setReason] = useState(''); const [error, setError] = useState(''); const [loading, setLoading] = useState(false);
  const [checkpoints, setCheckpoints] = useState<Checkpoint[]>([]); const [profiles, setProfiles] = useState(''); const [pins, setPins] = useState('');
  const [pending, setPending] = useState<{ input: Command; preview: Preview; revision: number } | null>(null);
  const focus = useRef<HTMLElement | null>(null); const e = mesa.encounters?.find(e => !e.ended);
  async function review(change: Record<string, unknown>) {
    focus.current = document.activeElement instanceof HTMLElement ? document.activeElement : null;
    setError(''); setLoading(true);
    try {
      const input: Command = { action: 22, tableChange: { ...change, reason } }; const revision = mesa.revision!;
      const preview = await api<Preview>(`/api/campaigns/${mesa.id}/table-preview`, { ...input, commandId: crypto.randomUUID(), expectedRevision: revision });
      setPending({ input: { ...input, tableChange: { ...input.tableChange, approval: preview.approval } }, preview, revision });
    } catch (err) { setError(err instanceof Error ? err.message : 'Confira os campos.'); }
    finally { setLoading(false); }
  }
  return <section className="panel" aria-label="Ferramentas da mesa"><h3>Ferramentas da mesa</h3>
    <label>Motivo da intervenção na mesa<textarea value={reason} onChange={e => setReason(e.target.value)} maxLength={1000} required /></label>
    <div className="actions"><button disabled={busy || loading} onClick={() => void review({ action: mesa.table?.paused ? 1 : 0 })}>{mesa.table?.paused ? 'Revisar retomada da mesa' : 'Revisar pausa da mesa'}</button></div>
    <details><summary>Corrigir a partir de uma fronteira segura</summary><p>A prévia lista todas as ações dependentes, inclusive as de outros participantes. Pause a mesa e resolva ou cancele reações, trajetos e descansos pendentes. A correção mantém auditoria e recibos e restaura o estado de jogo integral do trecho.</p>
      <button disabled={busy || loading} onClick={() => { setError(''); void api<Checkpoint[]>(`/api/campaigns/${mesa.id}/table-checkpoints`).then(setCheckpoints).catch(err => setError(String(err.message))); }}>Listar fronteiras de correção</button>
      <form onSubmit={event => { event.preventDefault(); const d = new FormData(event.currentTarget); void review({ action: 2, checkpointRevision: Number(d.get('checkpoint')) }); }}>
        <label>Estado anterior à ação<select name="checkpoint" required>{checkpoints.map(c => <option key={c.revision} value={c.revision}>Revisão {c.revision} · {c.action} · {c.at}</option>)}</select></label>
        <button disabled={busy || loading || !mesa.table?.paused || !mesa.table.safeBoundary || checkpoints.length === 0}>Revisar correção da mesa</button>
      </form></details>
    {e && <><details><summary>Alianças e controladores do encontro</summary>
      <form onSubmit={event => { event.preventDefault(); const d = new FormData(event.currentTarget); void review({ action: 4, encounterId: e.id, teams: e.participants.map(p => ({ characterId: p.characterId, team: String(d.get(p.characterId) || '') || null })) }); }}>
        {e.participants.map(p => <label key={p.characterId}>Aliança de {mesa.characters.find(c => c.id === p.characterId)?.name}<input name={p.characterId} defaultValue={e.profiles.find(n => n.characterId === p.characterId)?.team ?? ''} maxLength={80} /></label>)}
        <p>O mesmo nome identifica aliados. Depois do início, alterar alianças exige pausa e fronteira segura.</p><button disabled={busy || loading}>Revisar alianças</button>
      </form>
      <form onSubmit={event => { event.preventDefault(); const d = new FormData(event.currentTarget); void review({ action: 5, characterId: d.get('character'), userId: d.get('user'), control: d.get('control') === 'assign' }); }}>
        <label>Ficha do encontro<select name="character">{e.participants.map(p => <option key={p.characterId} value={p.characterId}>{mesa.characters.find(c => c.id === p.characterId)?.name}</option>)}</select></label>
        <label>Controlador da mesa<select name="user" required>{mesa.members.filter(m => m.role === 0).map(m => <option key={m.userId} value={m.userId}>{m.displayName}</option>)}</select></label>
        <label>Alteração de controle<select name="control"><option value="assign">Atribuir controle</option><option value="remove">Revogar controle</option></select></label><button disabled={busy || loading}>Revisar controlador</button>
      </form></details>
      <details><summary>Migração excepcional de revisões</summary><p>Pause em uma fronteira segura. A migração preserva posição, HP, energia, integridade e ações gastas. Instâncias já ativas mantêm suas revisões; os pins escolhidos valem para os próximos usos. Somente a versão de motor instalada é aceita.</p>
        <button type="button" onClick={() => { setProfiles(JSON.stringify(e.profiles, null, 2)); setPins(JSON.stringify(mesa.assets?.private?.scopes?.find(s => s.end === null)?.pins ?? [], null, 2)); }}>Carregar perfis e revisões vigentes</button>
        <form onSubmit={event => { event.preventDefault(); try { void review({ action: 3, encounterId: e.id, ruleVersion: 'combat-1', profiles: JSON.parse(profiles) as unknown, pins: JSON.parse(pins) as unknown }); } catch { setError('Confira os perfis e revisões JSON.'); } }}>
          <label>Perfis da migração (JSON)<textarea value={profiles} onChange={ev => setProfiles(ev.target.value)} required rows={8} /></label><label>Revisões dos próximos usos (JSON)<textarea value={pins} onChange={ev => setPins(ev.target.value)} required rows={4} /></label>
          <button disabled={busy || loading || !mesa.table?.paused || !mesa.table.safeBoundary}>Revisar migração de revisões</button>
        </form></details></>}
    {mesa.table?.corrections?.length ? <details><summary>Correções auditadas</summary><ul>{mesa.table.corrections.map(c => <li key={c.commandId}>Revisões {c.fromRevision}–{c.throughRevision}: {c.reason} · {c.invalidatedCommands.length} comandos corrigidos</li>)}</ul></details> : null}
    {error && <p role="alert">{error}</p>}
    {pending && pending.revision === mesa.revision && <Confirmation title="Confirmar intervenção na mesa?" confirmLabel="Confirmar intervenção" pending={busy} returnFocusTo={focus} onClose={() => setPending(null)} onConfirm={() => { void command(pending.input, pending.revision).then(ok => { if (ok) { setPending(null); setCheckpoints([]); } }); }}>
      <p>{pending.preview.summary}</p><ul className="table-review">{pending.preview.changes.map((c, i) => <li key={i}>{c}</li>)}</ul>
      {pending.preview.dependentActions.length > 0 && <><h3>Ações dependentes incluídas</h3><ol>{pending.preview.dependentActions.map((c, i) => <li key={i}>{c}</li>)}</ol></>}
    </Confirmation>}
  </section>;
}

export function PersistentReaction({ mesa, busy, command, inline }: Props & { inline: boolean }) {
  const e = mesa.encounters?.find(e => !e.ended && (e.reaction || e.divineMaintenance || e.anatomyProtection || e.damageReroll)); const protection = e?.anatomyProtection; const reroll = protection ? null : e?.damageReroll; const maintenance = e?.divineMaintenance; const key = protection ? `${e!.id}:${protection.id}` : reroll ? `${e!.id}:${reroll.id}` : maintenance ? `${e!.id}:${maintenance.id}` : e?.reaction ? `${e.id}:${e.reaction.id ?? e.reaction.kind + e.reaction.reactorId}` : '';
  const [dismissed, setDismissed] = useState(''); const ref = useRef<HTMLElement | null>(null); const visible = Boolean(key && !inline && dismissed !== key);
  useEffect(() => { if (visible) ref.current?.focus(); }, [visible, key]);
  if (!key) return null;
  return <><div className="reaction-notice"><span>{protection ? (mesa.table?.paused ? 'Escolha de proteção preservada durante a pausa.' : 'Um golpe vai ferir seu personagem. Escolha se quer proteger.') : reroll ? (mesa.table?.paused ? 'Escolha do dano preservada durante a pausa.' : 'Seu golpe acertou. Escolha se quer rerrolar o dano.') : maintenance ? (mesa.table?.paused ? 'Escolha de manutenção preservada durante a pausa.' : 'Há uma manutenção aguardando sua escolha.') : mesa.table?.paused ? 'Reação preservada durante a pausa.' : 'Há uma reação aguardando sua escolha.'}</span>{!inline && !visible && <button onClick={() => setDismissed('')}>{protection ? 'Abrir escolha de proteção' : reroll ? 'Abrir escolha do dano' : maintenance ? 'Abrir escolha de manutenção' : 'Abrir reação pendente'}</button>}</div>
    {visible && <section ref={ref} tabIndex={-1} className="reaction-popup" role="dialog" aria-modal="false" aria-label={protection ? 'Escolha de proteção persistente' : reroll ? 'Escolha do dano persistente' : maintenance ? 'Escolha de manutenção persistente' : 'Reação persistente'}><button onClick={() => setDismissed(key)}>{protection || reroll || maintenance ? 'Recolher escolha' : 'Recolher reação'}</button><p>Esta janela permanece na mesa se você recarregar ou trocar de seção. Fechar apenas recolhe o painel.</p><CombatPanel mesa={mesa} busy={busy} command={command} reactionOnly /></section>}
  </>;
}
