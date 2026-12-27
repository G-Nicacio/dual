import { useState } from 'react';
import { api } from './api';
import { chanceText } from './equipmentSets';
import { energyReason, equipmentReason, grantReason, hpReason, matchesSheetExplanation, sheetOrigins, spellReason, talentReason, voxReason, type ExplainedSheet, type SheetExplanation } from './sheetFacts';
import { SheetSummary } from './SheetSummary';

// Só leitura. Preparar de novo desmonta este painel, então a explicação é sempre da ficha que está na tela.
export function SheetExplanationPanel({ path, seal, selection, sheets, skillNames, masteryNames, disabled }: { path: string; seal: string; selection: object; sheets: ExplainedSheet[]; skillNames: Record<string, string>; masteryNames: Record<string, string>; disabled: boolean }) {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [answer, setAnswer] = useState<SheetExplanation | null>(null);
  async function read() {
    if (busy || disabled) return;
    setBusy(true); setError(''); setAnswer(null);
    try {
      const value = await api<SheetExplanation>(`${path}/starter-explanation`, { seal, selection });
      if (!matchesSheetExplanation(value, seal, sheets)) throw new Error('A resposta não corresponde a estas fichas. Nada foi mostrado.');
      setAnswer(value);
    } catch (e) { setError(e instanceof Error ? e.message : 'Não foi possível explicar as fichas.'); }
    finally { setBusy(false); }
  }
  return <section aria-label="Explicação das fichas"><h5>De onde veio cada escolha (opcional)</h5>
    <p className="muted">Diz o que você pediu, o que não tinha alternativa e o que foi sorteado, com a chance que valia. É só leitura e não muda nenhuma ficha. A explicação de atributos, perícias e maestrias fica na prévia, em “Como cada valor foi definido”.</p>
    <button type="button" disabled={busy || disabled} onClick={() => void read()}>{busy ? 'Explicando…' : 'Explicar as fichas'}</button>
    {error && <p className="error" role="alert">{error}</p>}
    {answer && <><ul>{sheetOrigins.map(item => <li key={item.title}><strong>{item.title}:</strong> {item.detail}</li>)}</ul>
      {answer.candidates.map((row, index) => { const absent = row.talents.filter(item => !item.present); return <article key={row.slot} aria-label={`Explicação do candidato ${row.slot + 1}`}>
        <h6>{sheets[index].name}</h6>
        <details><summary>Ficha como ela vai entrar na campanha</summary><SheetSummary sheet={row.summary} skillNames={skillNames} masteryNames={masteryNames} /></details>
        <p>HP: {hpReason(row.hp)}</p>
        <p>Energy: {row.energy ? energyReason(row.energy) : 'esta ficha não tem estoque registrado.'}</p>
        <p>Talentos:</p>
        <ul aria-label="Talentos da ficha">{row.talents.filter(item => item.present).map(item => <li key={item.id}><strong>{item.name}:</strong> {talentReason(item, row.talents)}</li>)}</ul>
        {absent.length > 0 && <details><summary>Talentos do gerador que ficaram de fora ({absent.length})</summary>
          <ul>{absent.map(item => <li key={item.id}>{item.name}: {item.origin === 1 ? 'impossível para este candidato, com as suas escolhas' : item.origin === 0 ? 'excluído por você' : item.chance === undefined ? 'não escolhido' : `tinha chance de ${chanceText(item.chance)}`}</li>)}</ul></details>}
        {row.equipment && <><p>Equipamento:</p><ul aria-label="Equipamento da ficha">{row.equipment.map(item => <li key={JSON.stringify([item.placement, item.modelId, item.version])}>{equipmentReason(item, sheets[index].equipment?.items ?? [])}</li>)}</ul></>}
        {row.vox && <><p>Vox: {voxReason(row.vox)}</p>{row.vox.spells.length > 0 && <ul aria-label="Vox da ficha">{row.vox.spells.map(item => <li key={JSON.stringify([item.id, item.version])}>{spellReason(item)}</li>)}</ul>}</>}
        {row.grants && <><p>Concessões:</p><ul aria-label="Concessões da ficha">{row.grants.map((item, position) => <li key={position}>{grantReason(item)}</li>)}</ul></>}
      </article>; })}</>}
  </section>;
}
