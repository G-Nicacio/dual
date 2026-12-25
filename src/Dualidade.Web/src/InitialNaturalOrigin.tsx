import { CreationRecord } from './CreationRecord';

type NaturalRecord = { recordedAt: string; attributes: { kind: number; value: number; budgetCost: number; source: string }[] };
type Allocation = { kind: number; naturalValue: number; naturalBudgetCost: number };
const number = (value: number) => value.toLocaleString('pt-BR');

// D09-027
export function InitialNaturalOrigin({ campaign, character, names, current }: { campaign: string; character: string; names: string[]; current: Allocation[] }) {
  return <CreationRecord<NaturalRecord> path={`/api/campaigns/${campaign}/characters/${character}/initial-naturals`}
    title="Atributo extraordinário concedido na criação do NPC" empty="Sem registro de atributo extraordinário na criação desta ficha.">{record => <>
      <ul>{record.attributes.map(item => {
        const now = current.find(entry => entry.kind === item.kind);
        return <li key={item.kind}>{names[item.kind]} natural {number(item.value)} · Custo {number(item.budgetCost)} · Fonte: {item.source}
          {now && <> (hoje, a ficha tem natural {number(now.naturalValue)} e custo {number(now.naturalBudgetCost)})</>}</li>;
      })}</ul>
      <p className="muted">É o que foi concedido naquele momento. A consulta não concede de novo, não transfere e não altera a ficha.</p>
    </>}</CreationRecord>;
}
