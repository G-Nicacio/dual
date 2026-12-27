import { useState } from 'react';
import { api, refusal } from './api';
import { checkSummary, matchesCheck, type StarterCheck } from './starterCheck';

// Aparece só depois de uma preparação recusada. Tirar da seleção não apaga nem descarta ninguém.
export function StarterCheckPanel({ path, selection, slots, disabled, onUnselect }: { path: string; selection: { expectedDraftRevision: number }; slots: number[]; disabled: boolean; onUnselect: (slots: number[]) => void }) {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [answer, setAnswer] = useState<StarterCheck | null>(null);
  async function check() {
    if (busy || disabled) return;
    setBusy(true); setError(''); setAnswer(null);
    try {
      const value = await api<StarterCheck>(`${path}/starter-check`, selection);
      if (!matchesCheck(value, selection.expectedDraftRevision, slots)) throw new Error('A resposta não corresponde a esta seleção. Nada foi mostrado.');
      setAnswer(value);
    } catch (e) { setError(e instanceof Error ? e.message : 'Não foi possível conferir um por um.'); }
    finally { setBusy(false); }
  }
  const wrong = answer?.candidates.filter(row => row.error) ?? [];
  return <section aria-label="Quem impede o lote">
    <p className="muted">A preparação vale para a seleção inteira. Se só alguns candidatos não fecham, dá para descobrir quais e seguir com os outros.</p>
    <button type="button" disabled={busy || disabled} onClick={() => void check()}>{busy ? 'Conferindo…' : 'Conferir um por um'}</button>
    {error && <p className="error" role="alert">{error}</p>}
    {answer && <><p role="status">{checkSummary(answer)}</p>
      {wrong.length > 0 && <ul aria-label="Quem não fecha">{wrong.map(row => <li key={row.slot}>Candidato {row.slot + 1}: {refusal(row.error!)}</li>)}</ul>}
      {wrong.length > 0 && wrong.length < answer.candidates.length && <button type="button" disabled={disabled} onClick={() => onUnselect(wrong.map(row => row.slot))}>Tirar da seleção quem não fecha</button>}
      {answer.together && <p role="status">Motivo do conjunto: {refusal(answer.together)}</p>}</>}
  </section>;
}
