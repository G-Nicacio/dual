import { useState } from 'react';
import { api } from './api';
import type { InitialDeficit } from './generationReview';

type Origin = { record: { recordedAt: string; hp?: InitialDeficit; energy?: InitialDeficit } | null };
const amount = (value: number) => String(value).replace('.', ',');

// Consulta do mestre ao que ele declarou na criação do NPC (D09-117). Só leitura: não compara, corrige nem atribui nada.
export function InitialDeficitOrigin({ campaign, character, unattributed }: { campaign: string; character: string; unattributed: number }) {
  const [origin, setOrigin] = useState<Origin | null>(null);
  const [error, setError] = useState('');
  async function read() {
    setOrigin(null); setError('');
    try { setOrigin(await api<Origin>(`/api/campaigns/${campaign}/characters/${character}/initial-deficits`)); }
    catch (failure) { setError(failure instanceof Error ? failure.message : 'Não foi possível concluir a solicitação.'); }
  }
  const record = origin?.record;
  return <details onToggle={event => { if (event.currentTarget.open) void read(); }}><summary>Déficit declarado na criação do NPC</summary>
    {error ? <p role="alert" className="error">{error}</p> : !origin ? <p role="status">Consultando o registro…</p>
      : !record ? <p>Sem registro de déficit inicial para esta ficha.</p> : <>
        <p>Registrado em {new Date(record.recordedAt).toLocaleString('pt-BR')}:</p>
        <ul>
          {record.hp && <li>HP: {amount(record.hp.amount)} abaixo do máximo · Fonte: {record.hp.source}</li>}
          {record.energy && <li>Energy: {amount(record.energy.amount)} abaixo da reserva · Fonte: {record.energy.source}</li>}
        </ul>
        <p className="muted">É o que foi declarado naquele momento, não o estado atual. Não indica lesão, causa ou recuperação e não altera a ficha.</p>
        {record.hp && <p>Hoje, a ficha tem {amount(unattributed)} de déficit de HP sem origem atribuída.</p>}
      </>}
  </details>;
}
