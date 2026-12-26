import { useState } from 'react';
import type { QuickPreview, ReviewRow } from './generationReview';
import { similarRecipe } from './similarRecipe';
import type { TemplateRecipe } from './templateLibrary';

export function SimilarPanel({ preview, rows, disabled, onForm }: { preview: QuickPreview; rows: ReviewRow[]; disabled: boolean; onForm: (recipe: TemplateRecipe, slot: number) => void }) {
  const [slot, setSlot] = useState(''), [margin, setMargin] = useState('15'), [error, setError] = useState('');
  function take() {
    const result = similarRecipe(preview, Number(slot), /^\d{1,3}$/.test(margin.trim()) ? Number(margin) : -1);
    if ('error' in result) { setError(result.error); return; }
    setError(''); onForm(result.recipe, Number(slot));
  }
  return <details><summary>Gerar parecidos com um NPC</summary>
    <p className="muted">Leva para o formulário o nível, o Potencial, o estoque, os atributos e as perícias deste NPC, com uma margem para mais e para menos, e as maestrias dele como preferência. Saem pessoas novas: nome, talentos, equipamento, travas e condições especiais não vão, e este NPC não muda.</p>
    <fieldset disabled={disabled}><legend>NPC de referência</legend>
      <label>NPC parecido com<select value={slot} onChange={e => { setSlot(e.target.value); setError(''); }}><option value="">Escolha um candidato</option>{rows.filter(row => !row.discarded).map(row => <option key={row.slot} value={row.slot}>Candidato {row.slot + 1}</option>)}</select></label>
      <label>Margem para mais e para menos (%)<input inputMode="numeric" maxLength={3} value={margin} onChange={e => { setMargin(e.target.value); setError(''); }} /></label>
      <button type="button" disabled={slot === ''} onClick={take}>Levar para o formulário</button></fieldset>
    {error && <p className="error" role="alert">{error}</p>}
  </details>;
}
