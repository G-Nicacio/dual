import { useState } from 'react';
import { api } from './api';
import { conventionalMasteries, type QuickPreview } from './generationReview';
import { dimensionNames, indexText, matchesPower, parseReference, powerNames, type PowerForm, type PowerReading } from './powerReading';

// Só leitura. O resultado fica preso à prévia que foi medida e some quando ela muda.
export function PowerReadingPanel({ campaign, preview, recipe, attributes, disabled }: { campaign: string; preview: QuickPreview; recipe: () => object; attributes: string[]; disabled: boolean }) {
  const [form, setForm] = useState<PowerForm>({ level: '', potential: '', stock: '' });
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [read, setRead] = useState<{ preview: QuickPreview; value: PowerReading } | null>(null);
  const reading = read?.preview === preview ? read.value : null;
  const change = (part: Partial<PowerForm>) => { setRead(null); setError(''); setForm(old => ({ ...old, ...part })); };
  async function measure() {
    if (busy || disabled) return;
    const parsed = parseReference(form); setRead(null);
    if (typeof parsed === 'string') { setError(parsed); return; }
    setBusy(true); setError('');
    try {
      const value = await api<PowerReading>(`/api/campaigns/${campaign}/generation/power-reading`, { recipe: recipe(), ...parsed });
      if (!matchesPower(value, preview, parsed.reference ?? { level: preview.level, potential: preview.potential, energyStock: preview.energyStock })) throw new Error('A resposta não corresponde a esta prévia. Nada foi mostrado.');
      setRead({ preview, value });
    } catch (e) { setError(e instanceof Error ? e.message : 'Não foi possível ler o poder.'); }
    finally { setBusy(false); }
  }
  return <details><summary>Índice de Poder por área (experimental)</summary>
    <p className="muted">Compara cada NPC com uma ficha de referência que divide os mesmos pontos por igual, sem equipamento. 100 é igualar a referência. As áreas ficam separadas de propósito: não há nota final, nem ligação com o nível de ameaça da história.</p>
    <form onSubmit={e => { e.preventDefault(); void measure(); }}><fieldset disabled={busy || disabled}><legend>Ficha de referência</legend>
      <p className="muted">Em branco, usa os números da receita. Para comparar grupos de níveis diferentes, use sempre a mesma referência.</p>
      <div className="actions">
        <label>Nível da referência<input inputMode="numeric" maxLength={2} value={form.level} onChange={e => change({ level: e.target.value })} /></label>
        <label>Potencial da referência<input inputMode="decimal" maxLength={7} value={form.potential} onChange={e => change({ potential: e.target.value })} /></label>
        <label>Estoque da referência<input inputMode="numeric" maxLength={10} value={form.stock} onChange={e => change({ stock: e.target.value })} /></label>
        <button type="submit">{busy ? 'Calculando…' : 'Ler o poder por área'}</button>
      </div>
    </fieldset></form>
    {error && <p className="error" role="alert">{error}</p>}
    {reading && <>
      <div className="table-review generation-comparison" tabIndex={0} role="region" aria-label="Índice de Poder por área"><table>
        <thead><tr><th scope="col">NPC</th>{powerNames.map(name => <th scope="col" key={name}>{name}</th>)}</tr></thead>
        <tbody>{reading.candidates.map(({ slot, partial, reading: own }) => <tr key={slot}>
          <th scope="row">Candidato {slot + 1}{partial && ' *'}<br /><small>{attributes[own.attribute]}{own.mastery ? `, ${conventionalMasteries[own.mastery]}` : ', sem maestria'}</small></th>
          {own.dimensions.map(item => <td key={item.measure}>{indexText(item)}</td>)}
        </tr>)}</tbody></table></div>
      {reading.candidates.some(row => row.partial) && <p role="note">* Este NPC tem natureza, Relíquia ou outra condição especial que estas contas não medem. O poder real dele pode ser maior.</p>}
      <p className="muted">Medido em {reading.measured.length} de {dimensionNames.length} áreas. Sem conta: {reading.unmeasured.map(id => dimensionNames[id].toLowerCase()).join(', ')}. Talentos, equipamento, Vox e técnicas também não entram.</p>
    </>}
  </details>;
}
