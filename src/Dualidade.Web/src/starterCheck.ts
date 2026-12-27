// D09-153: quem impede o lote. A confirmação continua sendo de todos ou de nenhum; isto só separa quem fecharia sozinho.
export type StarterCheck = { draftRevision: number; candidates: { slot: number; error?: string }[]; together?: string };
export const matchesCheck = (value: StarterCheck, revision: number, slots: number[]) => value.draftRevision === revision
  && JSON.stringify(value.candidates.map(row => row.slot)) === JSON.stringify([...slots].sort((a, b) => a - b)) && value.candidates.every(row => row.error === undefined || typeof row.error === 'string' && row.error !== '')
  && (value.together === undefined || typeof value.together === 'string' && value.together !== '' && value.candidates.filter(row => !row.error).length > 1);
export function checkSummary({ candidates, together }: StarterCheck): string {
  const wrong = candidates.filter(row => row.error).length;
  return wrong === 0 ? together ? 'Cada um fecharia sozinho. O que não fecha é o conjunto.' : 'Todos fecham com este pedido, sozinhos e juntos.'
    : wrong === candidates.length ? 'Nenhum dos selecionados fecha com este pedido. Mude o pedido em vez da seleção.'
      : `${candidates.length - wrong} de ${candidates.length} fecham com este pedido, e ${wrong === 1 ? 'um não fecha' : `${wrong} não fecham`}.${together ? ' Os que fecham sozinhos ainda não fecham juntos.' : ''}`;
}
