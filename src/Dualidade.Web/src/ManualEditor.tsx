import { useState } from 'react';
import { manualEditPlan, transferBudget, transferCaps, transferValues, trainedRank, type EditPlan, type QuickPreview, type ReviewRow, type TransferCategory } from './generationReview';

const categories: { id: TransferCategory; name: string }[] = [{ id: 'attribute', name: 'Atributos investidos' }, { id: 'skill', name: 'Perícias' }, { id: 'mastery', name: 'Maestrias' }];
const key = (category: TransferCategory, id: string) => `${category}:${id}`;

// D09-008 e 161: todos os valores de um NPC numa tela só. Quem usa dá uma chave por prévia e candidato, então os números nunca são de outra ficha.
export function ManualEditor({ preview, rows, slot, label, disabled, onApply }: { preview: QuickPreview; rows: ReviewRow[]; slot: number; label: (property: string) => string; disabled: boolean; onApply: (plan: EditPlan) => void }) {
  const shown = categories.filter(item => item.id !== 'mastery' || preview.masteryStatus === 'conventional_only').map(item => ({ ...item, values: transferValues(preview, slot, item.id), budget: transferBudget(preview, slot, item.id) }));
  const [text, setText] = useState<Record<string, string>>(() => Object.fromEntries(shown.flatMap(item => item.values.map(value => [key(item.id, value.id), String(value.points)]))));
  const typed = (category: TransferCategory, id: string) => /^\d{1,10}$/.test(text[key(category, id)].trim()) ? Number(text[key(category, id)]) : null;
  const sums = shown.map(item => { const values = item.values.map(value => typed(item.id, value.id)); return values.includes(null) ? null : item.budget - values.reduce<number>((sum, value) => sum + value!, 0); });
  const plan = sums.every(left => left === 0) ? manualEditPlan(preview, rows, slot, Object.fromEntries(shown.map(item => [item.id, item.values.map(value => ({ id: value.id, points: typed(item.id, value.id)! }))]))) : null;
  return <form aria-label="Editar valores" onSubmit={e => { e.preventDefault(); if (plan && !disabled) onApply(plan); }}>
    {shown.map((item, at) => <fieldset key={item.id}><legend>{item.name}</legend>
      <div className="actions">{item.values.map(value => { const training = item.id === 'mastery' ? trainedRank(preview, slot, value.id) : 0; return <label key={value.id}>{label(key(item.id, value.id))}{training > 0 && ` (treino ${training})`}
        <input inputMode="numeric" maxLength={10} value={text[key(item.id, value.id)]} onChange={e => setText(old => ({ ...old, [key(item.id, value.id)]: e.target.value }))} /></label>; })}</div>
      <p role="status">{sums[at] === null ? 'Preencha todos com números inteiros, sem sinal.' : sums[at] === 0 ? `Orçamento fechado: ${item.budget} pontos.` : sums[at]! > 0 ? `Faltam ${sums[at]} pontos para distribuir.` : `Passou ${-sums[at]!} pontos do orçamento.`}{item.id !== 'attribute' && ` Máximo ${transferCaps[item.id]} em cada.`}</p>
    </fieldset>)}
    <button disabled={disabled || !plan}>Aplicar valores em nova prévia</button>
  </form>;
}
