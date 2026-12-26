import type { FormEvent } from 'react';
import type { Health } from './resources';

export function TrwanieStatus({ frozen, hp, maximum, health, disabled, register }: { frozen: boolean; hp: number | null; maximum: number;
  health?: Health; disabled: boolean; register: (action: number, reason: string, focus: HTMLButtonElement | null) => void }) {
  function submit(e: FormEvent<HTMLFormElement>) {
    e.preventDefault(); const reason = String(new FormData(e.currentTarget).get('reason') ?? '');
    register(frozen ? 8 : 7, reason, document.activeElement instanceof HTMLButtonElement ? document.activeElement : null);
  }
  return <>{frozen && <p role="status">Trwanie: HP congelado em {hp}/{maximum}. Danos são diferidos; cura é descartada. Bloqueios neurológicos permanecem.</p>}
    {health && <details><summary>Trwanie — registro arbitrado do mestre</summary>
      <p>Registre somente a entrada ou o encerramento já arbitrados. Este registro não inventa nem cobra custo, ação, duração ou maestria da capacidade.</p>
      <form onSubmit={submit}><label>Fonte e decisão de Trwanie<input name="reason" required maxLength={1000} /></label>
        <button disabled={disabled}>{frozen ? 'Prévia do encerramento de Trwanie' : 'Prévia do congelamento de Trwanie'}</button></form>
      {health.trwanie && <><p>Impactos diferidos: {health.trwanie.impacts.length}; total: {health.trwanie.impacts.reduce((sum, i) => sum + i.components.reduce((n, c) => n + c.amount, 0), 0)}.</p>
        <ul>{health.trwanie.impacts.map(i => <li key={i.id}>{i.id}: {i.components.reduce((n, c) => n + c.amount, 0)} em {i.at}s</li>)}</ul></>}
      {(health.maximumNeutralizations ?? []).map(n => <p key={n.settlementId}>Redução {n.source.id}: parcela neutralizada {n.amount}. {n.released ? 'Origem removida; neutralização encerrada, sem bônus acumulável.' : 'Vínculo persistente com a redução; não depende do HP atual.'}</p>)}
      {health.trwanieSettlements?.at(-1)?.discarded ? <p>Última liquidação: a Auréola quebrou com Trwanie ativo. Os {health.trwanieSettlements.at(-1)!.total} de dano adiado foram descartados.</p>
        : health.trwanieSettlements?.at(-1) && <p>Última liquidação: {health.trwanieSettlements.at(-1)!.total} de dano agregado; perda efetiva {health.trwanieSettlements.at(-1)!.applied}.
        {health.trwanieSettlements.at(-1)!.attributionPending && ' Atribuição das parcelas no overkill exige arbitragem; a perda de HP já foi aplicada.'}</p>}
    </details>}
  </>;
}
