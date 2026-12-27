import { conflictText, refusalCause, type LimitCheck, type LimitRef } from './generationStatistics';

export function GenerationLimitCheck({ check, name }: { check: LimitCheck; name: (ref: LimitRef) => string }) {
  return <>
    {check.potentials.map(row => <div key={`${row.level}-${row.potential}`}>
      <p><strong>{row.level !== undefined && `Nível ${row.level} · `}Potencial {row.potential.toLocaleString('pt-BR', { maximumFractionDigits: 4 })}</strong>: {row.status === 0 ? 'os limites cabem.' : row.cause ? row.status === 1 ? `não cabe, mas não por causa de um limite: ${refusalCause(row.cause)}.` : `depende do candidato: em alguns sorteios, ${refusalCause(row.cause)}.`
        : row.status === 1 ? 'os limites não cabem.' : 'não dá para dizer. O resultado depende do plano ou do sorteio de cada candidato.'}</p>
      {row.conflicts.length > 0 && <ul>{row.conflicts.map(conflict => <li key={conflict.group}>{conflictText(conflict, name)}</li>)}</ul>}
    </div>)}
    <p className="muted">O motor testou a receita sem cada limite. Nada foi gerado, e nenhum limite foi alterado. Valores fixados num candidato não entram nesta conferência; se um deles esbarrar num limite, a própria edição mostra qual.</p>
  </>;
}
