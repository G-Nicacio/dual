import { bodyRangeText, checkNarrativeSet, emptyBand, fields, maximumBands, narrativeForm, type NarrativeForm, type NarrativeRecipe } from './narrative';
import { ReusableSetPanel } from './ReusableSetPanel';

// Nomes, idade, altura e peso opcionais da preparação. O gerador não traz lista nem tabela pronta: tudo aqui é digitado.
export function NarrativePanel({ campaign, revision, disabled, form, problem, recipe, onChange }: {
  campaign: string; revision: number; disabled: boolean; form: NarrativeForm; problem?: string; recipe: NarrativeRecipe | null; onChange: (form: NarrativeForm) => void;
}) {
  const edit = (index: number, key: (typeof fields)[number]['key'], side: 0 | 1, text: string) => onChange({ ...form, bands: form.bands.map((band, at) => at !== index ? band
    : { ...band, [key]: side === 0 ? [text, band[key][1]] : [band[key][0], text] }) });
  return <details><summary>Nomes, idade, altura e peso (opcional)</summary>
    <p className="muted">Em branco, nada é sorteado. O nome que você digitou na revisão fica; só quem está sem nome recebe um da lista. Não repetir vale só para o sorteio: nome digitado igual a outro, ou a alguém da campanha, continua como você escreveu. Idade congelada de Imortal também fica, e só escolhe a faixa.</p>
    <fieldset disabled={disabled}>
      <label>Lista de nomes, um por linha<textarea rows={4} value={form.names} onChange={e => onChange({ ...form, names: e.target.value })} /></label>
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
