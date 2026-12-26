import { useState } from 'react';
import { applyArchetypes, archetypes, maximumArchetypes, ownArchetype, type OwnArchetypes } from './archetypes';
import { OwnArchetypePanel } from './OwnArchetypePanel';
import { conventionalMasteries } from './generationReview';
import type { TemplateRecipe } from './templateLibrary';

type Part = { id: string; weight: string };
export function ArchetypePanel({ campaign, revision, disabled, labels, read, onForm }: { campaign: string; revision: number; disabled: boolean; labels: { attributes: string[]; skills: Record<string, string> };
  read: () => TemplateRecipe | null; onForm: (recipe: TemplateRecipe, note: string) => void }) {
  const [parts, setParts] = useState<Part[]>([{ id: 'generalist', weight: '1' }]);
  const [own, setOwn] = useState<OwnArchetypes>({});
  const known: OwnArchetypes = { ...archetypes, ...own };
  const [error, setError] = useState('');
  const change = (index: number, next: Partial<Part>) => { setError(''); setParts(old => old.map((part, i) => i === index ? { ...part, ...next } : part)); };
  const names = (ids: readonly string[], known: Record<string, string>) => ids.map(id => known[id]).join(', ') || 'nenhuma';
  const mixed = parts.length > 1;
  function apply() {
    const current = read();
    if (!current) { setError('O formulário da receita tem um campo inválido. Corrija-o antes; nada foi mudado.'); return; }
    const result = applyArchetypes(current, parts.map(part => ({ id: part.id, weight: mixed ? Number(part.weight || NaN) : 1 })), Object.keys(labels.skills), Object.keys(conventionalMasteries), own);
    if ('error' in result) { setError(result.error); return; }
    setError('');
    onForm(result.recipe, `${mixed ? 'a mistura' : 'o arquétipo'} ${parts.map(part => `${known[part.id].label}${mixed ? ` (peso ${part.weight})` : ''}`).join(' com ')}. Só as preferências mudaram; ajuste o que quiser.`
      + (result.kept.length ? ` Continuam excluídas, como você pediu: ${names(result.kept, labels.skills)}.` : ''));
  }
  return <details>
    <summary>Arquétipo (opcional)</summary>
    <p className="muted">Preenche as preferências de atributos, perícias e maestrias da receita abaixo. Não é classe, não concede nada e não garante valores: o sorteio, os limites e os requisitos continuam valendo. Os pesos são experimentais.</p>
    <fieldset disabled={disabled}><legend>Arquétipos da receita</legend>
      {parts.map((part, index) => {
        const item = known[part.id];
        return <div key={index}>
          <label>Arquétipo {index + 1}<select value={part.id} onChange={e => change(index, { id: e.target.value })}>
            {Object.keys(known).map(id => <option key={id} value={id}>{known[id].label}</option>)}</select></label>
          {mixed && <label>Peso do arquétipo {index + 1}<input inputMode="numeric" maxLength={3} value={part.weight} onChange={e => change(index, { weight: e.target.value })} /></label>}
          <p className="muted">{item.strength === 0 ? 'Sem preferência: os seis atributos têm o mesmo peso, escrito na receita. É uma tendência ao equilíbrio, não uma trava.' : `Força ${item.strength}% · principais ${item.primary.map(kind => labels.attributes[kind]).join(' e ')} · secundários ${item.secondary.map(kind => labels.attributes[kind]).join(' e ')} · perícias: ${names([...item.skills, ...(item.lesserSkills ?? [])], labels.skills)} · maestrias: ${names([...item.masteries, ...(item.lesserMasteries ?? [])], conventionalMasteries)}.`}{item.note && ` ${item.note}`}</p>
          {mixed && <button type="button" onClick={() => { setError(''); setParts(old => old.filter((_, i) => i !== index)); }}>Tirar arquétipo {index + 1}</button>}
        </div>;
      })}
      {parts.length < maximumArchetypes && <button type="button" onClick={() => setParts(old => [...old, { id: Object.keys(known).find(id => !old.some(part => part.id === id))!, weight: '1' }])}>Misturar com outro arquétipo</button>}
      <button type="button" onClick={apply}>Usar {mixed ? 'a mistura' : 'o arquétipo'} na receita</button>
      {mixed && <p className="muted">A mistura soma as preferências em um orçamento só. Ela preenche um peso por atributo, perícia e maestria nos limites da receita.</p>}
      {error && <p className="error" role="alert">{error}</p>}
    </fieldset>
    <OwnArchetypePanel campaign={campaign} revision={revision} disabled={disabled} labels={labels} onUse={(recipe, id, label) => setOwn(old => ({ ...old, [id]: ownArchetype(recipe, label) }))} />
  </details>;
}
