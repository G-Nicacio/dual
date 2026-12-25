import { useState, type ReactNode } from 'react';
import { naturalPlan, withoutNatural, type NaturalGrant, type NaturalPlan, type QuickPreview } from './generationReview';

// Atributo natural extraordinário (D09-027). Nada vem preenchido: valor, custo e fonte são sempre do mestre.
export function GenerationNaturalGrants({ preview, slot, names, disabled, onApply }: {
  preview: QuickPreview; slot: number; names: string[]; disabled: boolean; onApply: (plan: NaturalPlan) => void;
}) {
  const [kind, setKind] = useState('');
  const [value, setValue] = useState('');
  const [cost, setCost] = useState('');
  const [source, setSource] = useState('');
  const own = (preview.initialNaturals ?? []).filter(grant => grant.slot === slot);
  const plan = (newId: () => string) => naturalPlan(preview, slot, kind, value, cost, source, newId);
  const ready = plan(() => '') !== null;
  return <details><summary>Atributo natural extraordinário (opcional)</summary>
    <NaturalGrantList grants={own} names={names}>{grant => <button type="button" disabled={disabled}
      onClick={() => onApply(withoutNatural(preview, slot, grant.kind))}>Remover {names[grant.kind]} extraordinário do candidato {slot + 1}</button>}</NaturalGrantList>
    <fieldset disabled={disabled}><legend>Concessão ao candidato {slot + 1}</legend>
      <label>Atributo extraordinário do candidato {slot + 1}<select value={kind} onChange={e => setKind(e.target.value)}>
        <option value="">Escolha</option>{names.map((name, index) => <option key={name} value={index}>{name}</option>)}
      </select></label>
      <label>Valor natural do candidato {slot + 1}<input inputMode="numeric" maxLength={7} value={value} onChange={e => setValue(e.target.value)} /></label>
      <label>Custo no orçamento do candidato {slot + 1}<input inputMode="numeric" maxLength={7} value={cost} onChange={e => setCost(e.target.value)} /></label>
      <label>Fonte da concessão ao candidato {slot + 1}<input maxLength={300} value={source} onChange={e => setSource(e.target.value)} /></label>
      <button type="button" disabled={!ready} onClick={() => { const next = plan(() => crypto.randomUUID()); if (next) onApply(next); }}>Atribuir ao candidato {slot + 1}</button>
    </fieldset>
    <p className="muted">Só por decisão do mestre, para este candidato: o gerador nunca sorteia um natural acima de 10. O valor precisa ser inteiro e maior que 10. O custo sai do orçamento de atributos e pode ser zero, se for essa a sua decisão; o resto da ficha é montado em volta. Não dá classe, raça, talento, acesso nem Potencial, e não entra no template. Cada atribuição serve para um único NPC: cópias do rascunho são recusadas, e outra versão da mesma prévia não cria um segundo.</p>
  </details>;
}

export function NaturalGrantList({ grants, names, children }: { grants: NaturalGrant[]; names: string[]; children?: (grant: NaturalGrant) => ReactNode }) {
  return <>{grants.map(grant => <p key={grant.kind}>{names[grant.kind]} natural {grant.value.toLocaleString('pt-BR')} · Custo {grant.budgetCost.toLocaleString('pt-BR')} · Fonte: {grant.source} {children?.(grant)}</p>)}</>;
}
