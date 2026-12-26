import type { ReactNode } from 'react';
import type { Talent } from './mesa';
import { depthText, talentDepths, talentModes, usesFactor, withoutPreference, type StrandedPreference, type TalentForm } from './talentPreferences';

export function TalentPreferencePanel({ talents, withheld, stranded, form, disabled, missing, library, depth, onDepth, onChange }: { depth: number; onDepth: (depth: number) => void; talents: Talent[]; withheld: Talent[]; stranded: StrandedPreference[]; form: TalentForm; disabled: boolean; missing: boolean; library: ReactNode; onChange: (form: TalentForm) => void }) {
  const names = (ids: string[]) => ids.map(id => talents.find(item => item.id === id)?.name ?? id).join(', ');
  const set = (ids: string[], change: Partial<TalentForm[string]>) => onChange({ ...form, ...Object.fromEntries(ids.map(id => [id, { ...(form[id] ?? { mode: 0, factor: '' }), ...change }])) });
  const chosen = Object.values(form).filter(item => item.mode).length;
  const reset = <button type="button" disabled={disabled} onClick={() => onChange({})}>Voltar todos para automático</button>;
  return <>{stranded.length > 0 && <div role="alert" aria-label="Preferências de talento indisponíveis">
    <p>Você escolheu talentos que não estão mais autorizados no catálogo desta mesa. Nada é preparado até você retirar cada escolha, ou até o talento voltar a ser autorizado:</p>
    <ul>{stranded.map(item => <li key={item.id}>{item.name}: {talentModes[item.mode].toLowerCase()}{usesFactor(item.mode) && item.factor.trim() && `, ${item.factor.trim()} vezes`}{' '}
      <button type="button" disabled={disabled} onClick={() => onChange(withoutPreference(form, item.id))}>Retirar preferência de {item.name}</button></li>)}</ul>
    {reset}
  </div>}<details><summary>Preferências de talento (opcional){chosen > 0 && `: ${chosen}`}{depth !== 0 && ` · ${talentDepths.find(([value]) => value === depth)![1].toLowerCase()}`}</summary>
    <p className="muted">O servidor sorteia um pacote que gasta todos os pontos e traz os pré-requisitos. Aqui você pesa esse sorteio, para todos os selecionados. Obrigatório entra com os pré-requisitos dele; excluído também tira quem depende dele. Preferido e desfavorecido usam o número de vezes que você digitar, sem garantia. A preferência fica local à confirmação e não é salva no rascunho.</p>
    <label>Profundidade ou amplitude<select disabled={disabled} value={depth} onChange={e => onDepth(Number(e.target.value))}>{talentDepths.map(([value, name]) => <option key={value} value={value}>{name}</option>)}</select></label>
    <p className="muted">{depth ? depthText(depth) : 'Fundo leva mais longe poucas linhas de talento; amplo espalha por várias.'} É peso, não cota: pontos, requisitos e o que você marcar abaixo continuam valendo.</p>
    {withheld.length > 0 && <p role="status">Sem autorização de uso no catálogo, fora do sorteio: {withheld.map(item => item.name).join(', ')}.</p>}
    {talents.length === 0 ? <p>Instale antes o catálogo experimental de talentos.</p> : <fieldset disabled={disabled}><legend>Talentos do catálogo com versão do gerador</legend>
      <p className="muted">A lista segue a versão e a autorização do catálogo. Na preparação, o servidor confere o conteúdo exato de cada talento; o que não conferir fica fora do sorteio.</p>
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
      {chosen > 0 && stranded.length === 0 && reset}
    </fieldset>}
    {library}
  </details></>;
}
