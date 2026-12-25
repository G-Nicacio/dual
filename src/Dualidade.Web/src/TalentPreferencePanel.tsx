import type { Talent } from './mesa';
import { talentModes, usesFactor, type TalentForm } from './talentPreferences';

export function TalentPreferencePanel({ talents, form, disabled, missing, onChange }: { talents: Talent[]; form: TalentForm; disabled: boolean; missing: boolean; onChange: (form: TalentForm) => void }) {
  const names = (ids: string[]) => ids.map(id => talents.find(item => item.id === id)?.name ?? id).join(', ');
  const set = (ids: string[], change: Partial<TalentForm[string]>) => onChange({ ...form, ...Object.fromEntries(ids.map(id => [id, { ...(form[id] ?? { mode: 0, factor: '' }), ...change }])) });
  const chosen = talents.filter(item => form[item.id]?.mode).length;
  return <details><summary>Preferências de talento (opcional){chosen > 0 && `: ${chosen}`}</summary>
    <p className="muted">O servidor sorteia um pacote que gasta todos os pontos e traz os pré-requisitos. Aqui você pesa esse sorteio, para todos os selecionados. Obrigatório entra com os pré-requisitos dele; excluído também tira quem depende dele. Preferido e desfavorecido usam o número de vezes que você digitar, sem garantia. A preferência fica local à confirmação e não é salva no rascunho.</p>
    {talents.length === 0 ? <p>Instale antes o catálogo experimental de talentos.</p> : <fieldset disabled={disabled}><legend>Talentos que o gerador distribui</legend>
      {[...new Set(talents.map(item => item.category))].map(category => {
        const rows = talents.filter(item => item.category === category);
        return <details key={category}><summary>{category}</summary>
          <label>Todos de {category}<select value="" onChange={e => { if (e.target.value) set(rows.map(item => item.id), { mode: Number(e.target.value) }); }}>
            <option value="">Escolha para mudar o grupo</option>{[0, 2, 3, 4].map(mode => <option key={mode} value={mode}>{talentModes[mode]}</option>)}</select></label>
          {rows.map(item => { const mode = form[item.id]?.mode ?? 0; return <div key={item.id}>
            <label>{item.name}<select value={mode} onChange={e => set([item.id], { mode: Number(e.target.value) })}>{talentModes.map((name, value) => <option key={name} value={value}>{name}</option>)}</select></label>
            {usesFactor(mode) && <label>Quantas vezes {mode === 2 ? 'mais' : 'menos'}: {item.name}<input inputMode="numeric" maxLength={4} value={form[item.id].factor} onChange={e => set([item.id], { factor: e.target.value })} /></label>}
            <p className="muted">{item.description}{item.prerequisites.length > 0 && ` Exige ${names(item.prerequisites)}.`}</p>
          </div>; })}
        </details>; })}
      {missing && <p role="status">Digite de 2 a 1.000 em cada talento preferido ou desfavorecido. Nenhum número é suposto.</p>}
      {chosen > 0 && <button type="button" onClick={() => onChange({})}>Voltar todos para automático</button>}
    </fieldset>}
  </details>;
}
