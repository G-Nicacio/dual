import { useState } from 'react';
import { api } from './api';
import { conventionalMasteries, masteryName, roleNames } from './generationReview';
import type { Character, Mesa } from './mesa';
import { effectRow, focusKeys, focusNames, outcomeText } from './optimization';
import { matchesRebalance, parseFocus, rebalanceChanges, rebalanceEdit, removalText, talentsMoved, type RebalanceRequest, type RebalanceSuggestion } from './rebalance';

// D09-171: o mestre trava o que quer manter, pede uma divisão melhor e leva o resultado para a prévia da edição administrativa.
export function RebalancePanel({ mesa, character, disabled, attributes, skillName, onPrepare }: { mesa: Mesa; character: Character; disabled: boolean; attributes: string[]; skillName: (id: string) => string;
  onPrepare: (change: Record<string, unknown>) => void }) {
  const sheet = character.sheet!, investments = sheet.investments, trained = sheet.masteries.filter(item => item.rank > 0 && conventionalMasteries[item.groupId]);
  const talentName = (id: string) => mesa.talentCatalog?.find(item => item.id === id)?.name ?? id;
  const [withRanks, setWithRanks] = useState(false), [withTalents, setWithTalents] = useState(false), [fates, setFates] = useState<Record<string, string>>({});
  const [busy, setBusy] = useState(false), [error, setError] = useState(''), [reason, setReason] = useState(''), [read, setRead] = useState<RebalanceSuggestion | null>(null);
  // Qualquer mudança na campanha envelhece a sugestão.
  const found = read?.campaignRevision === mesa.revision ? read : null, changes = found ? rebalanceChanges(found, attributes, skillName) : [];
  async function suggest(form: FormData) {
    if (busy) return;
    const text = (name: string) => String(form.get(name) ?? ''), focus = parseFocus(key => text(`focus-${key}`)), coherence = Number(text('coherence'));
    setRead(null); setError('');
    if (!focus) { setError('Cada foco vai de 0 a 10, e ao menos um precisa ser maior que zero.'); return; }
    if (!/^\d{1,3}$/.test(text('coherence')) || coherence > 100) { setError('A coerência vai de 0 a 100%.'); return; }
    const request: RebalanceRequest = { expectedRevision: mesa.revision!, focus, coherence: coherence / 100, careful: form.has('careful'), keepAttributes: form.getAll('keepAttribute').map(Number), keepSkills: form.getAll('keepSkill').map(String),
      ...(text('attribute') !== '' && { attribute: Number(text('attribute')) }), ...(text('mastery') !== '' && { mastery: text('mastery') }),
      ...((withRanks || withTalents) && { role: Number(text('role')) }), ...(withRanks && { ranks: true as const, keepMasteries: form.getAll('keepMastery').map(String) }),
      ...(withTalents && { talents: true as const, keepTalents: sheet.talents.map(item => item.definitionId).filter(id => fates[id] === 'keep'), dropTalents: sheet.talents.map(item => item.definitionId).filter(id => fates[id] === 'drop') }) };
    setBusy(true);
    try {
      const value = await api<RebalanceSuggestion>(`/api/campaigns/${mesa.id}/characters/${character.id}/rebalance-suggestion`, request);
      if (!matchesRebalance(value, character.id, request, { investments, skills: sheet.skills, masteries: sheet.masteries, talents: sheet.talents })) throw new Error('A resposta não corresponde a esta ficha. Nada foi mostrado.');
      setRead(value);
    } catch (e) { setError(e instanceof Error ? e.message : 'Não foi possível sugerir.'); } finally { setBusy(false); }
  }
  return <details><summary>Rebalancear pontos do NPC</summary>
    <p className="muted">Sugere outra divisão dos pontos já gastos. Não cria ponto, não mexe em atributo natural, HP, Energy, usos ou histórico, e nada muda antes de você confirmar. Postos e talentos comprados só entram se você marcar; o que foi aprendido, treinado ou concedido fica como está.</p>
    <form aria-label="Pedir sugestão de rebalanceamento" onChange={() => setRead(null)} onSubmit={e => { e.preventDefault(); void suggest(new FormData(e.currentTarget)); }}><fieldset disabled={disabled || busy}><legend>O que buscar</legend>
      {focusKeys.map(key => <label key={key}>Foco do rebalanceamento em {focusNames[key]}<input name={`focus-${key}`} inputMode="numeric" maxLength={2} defaultValue="1" /></label>)}
      <label>Manter a ficha parecida, em %<input name="coherence" inputMode="numeric" maxLength={3} defaultValue="50" /></label>
      <label>Atributo de ataque<select name="attribute"><option value="">A busca escolhe entre FOR, VEL e PRE</option>{attributes.map((name, kind) => <option key={name} value={kind}>{name}</option>)}</select></label>
      <label>Maestria de ataque<select name="mastery"><option value="">A busca escolhe</option>{trained.map(item => <option key={item.groupId} value={item.groupId}>{conventionalMasteries[item.groupId]}</option>)}</select></label>
      <label className="checkbox"><input type="checkbox" name="careful" /> Busca cuidadosa</label>
      <label className="checkbox"><input type="checkbox" checked={withRanks} onChange={e => setWithRanks(e.target.checked)} /> Redistribuir postos de maestria comprados</label>
      {withRanks && <p role="note">Entram armas, escudos, Vox e as capacidades raciais que este NPC já conhece. O que foi aprendido ou treinado fica.</p>}
      <label className="checkbox"><input type="checkbox" checked={withTalents} onChange={e => setWithTalents(e.target.checked)} /> Trocar talentos comprados</label>
      {(withRanks || withTalents) && <label>Papel do NPC no rebalanceamento<select name="role" defaultValue="0">{roleNames.map((name, value) => <option key={name} value={value}>{name}</option>)}</select></label>}
      {withRanks && sheet.masteries.some(item => item.rank > 0) && <fieldset><legend>Maestrias que não mudam</legend><div className="actions">
        {sheet.masteries.filter(item => item.rank > 0).map(item => <label className="checkbox" key={item.groupId}><input type="checkbox" name="keepMastery" value={item.groupId} />Manter {masteryName(item.groupId)} (posto {item.rank}, {item.purchasedPoints} comprado{item.purchasedPoints === 1 ? '' : 's'})</label>)}</div></fieldset>}
      {withTalents && <fieldset><legend>Talentos da ficha</legend>
        <p className="muted">Tirar um talento também tira quem depende dele. Os que não provam ter sido comprados não saem.</p>
        {sheet.talents.map(item => <label key={item.definitionId}>{talentName(item.definitionId)}<select value={fates[item.definitionId] ?? ''} onChange={e => setFates(old => ({ ...old, [item.definitionId]: e.target.value }))}>
          <option value="">A busca decide</option><option value="keep">Manter</option><option value="drop">Tirar</option></select></label>)}</fieldset>}
      <details><summary>Travar valores atuais</summary><div className="actions">
        {investments.map(row => <label className="checkbox" key={row.kind}><input type="checkbox" name="keepAttribute" value={row.kind} />Manter {attributes[row.kind]} ({row.investedPoints})</label>)}
        {sheet.skills.map(row => <label className="checkbox" key={row.id}><input type="checkbox" name="keepSkill" value={row.id} />Manter {skillName(row.id)} ({row.points})</label>)}</div></details>
      <button type="submit">{busy ? 'Calculando…' : 'Sugerir rebalanceamento'}</button></fieldset></form>
    {error && <p className="error" role="alert">{error}</p>}
    {found && <section aria-label="Rebalanceamento sugerido"><p role="status">{outcomeText(found.outcome)}</p>
      {found.ranks?.rows.some(row => row.protected) && <p role="note">Protegidas, porque o registro antigo não separa comprado de aprendido: {found.ranks.rows.filter(row => row.protected).map(row => masteryName(row.id)).join(', ')}.</p>}
      {!!found.talents?.choice.protected.length && <p role="note">Talentos que ficam, porque não provam ter sido comprados: {found.talents.choice.protected.map(talentName).join(', ')}.</p>}
      {changes.length === 0 && !talentsMoved(found) ? <p>Nenhuma troca sugerida. A ficha continua como está.</p> : <>
        <ul>{changes.map(row => <li key={row.name}>{row.name}: {row.before} passa a {row.after}</li>)}</ul>
        {talentsMoved(found) && <ul aria-label="Troca de talentos">{found.talents!.choice.removed.map(item => <li key={item.id}>{removalText(item, talentName)}</li>)}
          {found.talents!.choice.after.filter(pin => !found.talents!.choice.before.some(old => old.id === pin.id)).map(pin => <li key={pin.id}>Entra {talentName(pin.id)}.</li>)}</ul>}
        <div className="table-review" tabIndex={0} role="region" aria-label="Efeito do rebalanceamento"><table><thead><tr><th scope="col">Medida</th><th scope="col">Antes</th><th scope="col">Depois</th></tr></thead>
          <tbody>{found.outcome.effects.map(effect => { const row = effectRow(effect); return <tr key={effect.measure}><th scope="row">{row.name}</th><td>{row.before}</td><td>{row.after}</td></tr>; })}</tbody></table></div>
        <p className="muted">São estimativas contra uma ficha do mesmo nível que divide os pontos por igual, sem equipamento. Não garantem o melhor possível.</p>
        <label>Motivo do rebalanceamento<input value={reason} maxLength={1000} onChange={e => setReason(e.target.value)} /></label>
        <button type="button" disabled={disabled || !reason.trim()} onClick={() => onPrepare({ action: 25, reason: reason.trim(), ...rebalanceEdit(found) })}>Prévia do rebalanceamento</button></>}
    </section>}
  </details>;
}
