import { useState } from 'react';
import { maximumSuggestions, nameStyles, suggestNames, type NameStyle } from './nameSuggestions';
import { bodyRangeText, checkNarrativeSet, emptyBand, fields, maximumBands, narrativeForm, type NarrativeForm, type NarrativeRecipe } from './narrative';
import { ReusableSetPanel } from './ReusableSetPanel';

// Nomes, idade, altura e peso opcionais da preparação. Faixas são sempre digitadas; nomes podem ser digitados ou sugeridos por som.
export function NarrativePanel({ campaign, revision, disabled, form, problem, recipe, onChange }: {
  campaign: string; revision: number; disabled: boolean; form: NarrativeForm; problem?: string; recipe: NarrativeRecipe | null; onChange: (form: NarrativeForm) => void;
}) {
  const [style, setStyle] = useState<NameStyle>('soft'), [quantity, setQuantity] = useState('20'), [seed, setSeed] = useState('1'), [added, setAdded] = useState('');
  function suggest() {
    const present = form.names.split('\n').map(name => name.trim()).filter(Boolean);
    const wanted = /^\d{1,3}$/.test(quantity.trim()) ? Number(quantity) : 0, names = suggestNames(style, wanted, seed.trim(), present);
    if (names.length === 0) { setAdded(`Peça de 1 a ${maximumSuggestions} nomes por vez.`); return; }
    onChange({ ...form, names: [...present, ...names].join('\n') });
    setAdded(`${names.length} ${names.length === 1 ? 'nome acrescentado' : 'nomes acrescentados'} à lista. Apague ou troque o que não servir.`);
  }
  const edit = (index: number, key: (typeof fields)[number]['key'], side: 0 | 1, text: string) => onChange({ ...form, bands: form.bands.map((band, at) => at !== index ? band
    : { ...band, [key]: side === 0 ? [text, band[key][1]] : [band[key][0], text] }) });
  return <details><summary>Nomes, idade, altura e peso (opcional)</summary>
    <p className="muted">Em branco, nada é sorteado. O nome que você digitou na revisão fica; só quem está sem nome recebe um da lista. Não repetir vale só para o sorteio: nome digitado igual a outro, ou a alguém da campanha, continua como você escreveu. Idade congelada de Imortal também fica, e só escolhe a faixa.</p>
    <fieldset disabled={disabled}>
      <label>Lista de nomes, um por linha<textarea rows={4} value={form.names} onChange={e => onChange({ ...form, names: e.target.value })} /></label>
      <fieldset><legend>Sugerir nomes</legend>
        <div className="actions">
          <label>Som<select value={style} onChange={e => setStyle(e.target.value as NameStyle)}>{Object.entries(nameStyles).map(([id, item]) => <option key={id} value={id}>{item.label}</option>)}</select></label>
          <label>Quantos nomes<input inputMode="numeric" maxLength={3} value={quantity} onChange={e => setQuantity(e.target.value)} /></label>
          <label>Semente dos nomes<input maxLength={40} value={seed} onChange={e => setSeed(e.target.value)} /></label>
          <button type="button" onClick={suggest}>Acrescentar à lista</button>
        </div>
        <p className="muted">Os nomes são montados por sílabas neste navegador, sem internet. O estilo é só de som: não indica raça, povo nem cultura. A mesma semente traz os mesmos nomes; os que já estão na lista não se repetem.</p>
        <p className="muted" role="status">{added}</p>
      </fieldset>
      <label className="checkbox"><input type="checkbox" checked={form.unique} onChange={e => onChange({ ...form, unique: e.target.checked })} />Não repetir nomes sorteados, nem os que a campanha já usa</label>
      {form.bands.map((band, index) => <fieldset key={index}><legend>Faixa {index + 1}</legend>
        {fields.map(({ key, label, unit, places }) => <div className="actions" key={key}>
          {([0, 1] as const).map(side => <label key={side}>{label}, {side === 0 ? 'mínimo' : 'máximo'} da faixa {index + 1} ({unit})
            <input inputMode={places ? 'decimal' : 'numeric'} maxLength={12} value={band[key][side]} onChange={e => edit(index, key, side, e.target.value)} /></label>)}
        </div>)}
        {form.bands.length > 1 && <button type="button" onClick={() => onChange({ ...form, bands: form.bands.filter((_, at) => at !== index) })}>Remover faixa {index + 1}</button>}
      </fieldset>)}
      {form.bands.length < maximumBands && <button type="button" onClick={() => onChange({ ...form, bands: [...form.bands, emptyBand()] })}>Adicionar faixa de idade</button>}
    </fieldset>
    <p className="muted">Altura e peso juntos pedem a relação entre os dois, o peso dividido pela altura ao quadrado, para não saírem combinações sem sentido. O sistema não tem limite próprio por raça ou idade: valem os seus. Cada ano permitido tem a mesma chance.</p>
    {problem && <p role="status">{problem}</p>}
    <ReusableSetPanel campaign={campaign} revision={revision} disabled={disabled} library="narrative-sets" title="Conjuntos de nomes e características" heading="Nomes e características reutilizáveis" check={checkNarrativeSet}
      intro="Listas e faixas guardadas nesta campanha, só para o mestre. Usar um conjunto troca tudo o que está acima. Salvar cria versão nova e guarda as anteriores."
      used="Nenhum NPC mudou: prepare as fichas e confirme." recipe={recipe} onUse={chosen => onChange(narrativeForm(chosen))}
      describe={chosen => <>{chosen.names && <p>{chosen.names.length} {chosen.names.length === 1 ? 'nome' : 'nomes'}{chosen.uniqueNames ? ', sem repetir' : ''}: {chosen.names.slice(0, 10).join(', ')}{chosen.names.length > 10 ? ' e outros' : ''}</p>}
        {chosen.bodies && <ul>{chosen.bodies.map((body, index) => <li key={index}>{bodyRangeText(body)}</li>)}</ul>}</>} />
  </details>;
}
