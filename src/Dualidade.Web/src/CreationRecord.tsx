import { useState, type ReactNode } from 'react';
import { api } from './api';

// Consulta do mestre ao que ele declarou na criação do NPC. Só leitura: não compara, corrige nem concede nada.
export function CreationRecord<T extends { recordedAt: string }>({ path, title, empty, children }: {
  path: string; title: string; empty: string; children: (record: T) => ReactNode;
}) {
  const [answer, setAnswer] = useState<{ record: T | null } | null>(null);
  const [error, setError] = useState('');
  async function read() {
    setAnswer(null); setError('');
    try { setAnswer(await api<{ record: T | null }>(path)); }
    catch (failure) { setError(failure instanceof Error ? failure.message : 'Não foi possível concluir a solicitação.'); }
  }
  const record = answer?.record;
  return <details onToggle={event => { if (event.currentTarget.open) void read(); }}><summary>{title}</summary>
    {error ? <p role="alert" className="error">{error}</p> : !answer ? <p role="status">Consultando o registro…</p>
      : !record ? <p>{empty}</p> : <>
        <p>Registrado em {new Date(record.recordedAt).toLocaleString('pt-BR')}:</p>
        {children(record)}
      </>}
  </details>;
}
