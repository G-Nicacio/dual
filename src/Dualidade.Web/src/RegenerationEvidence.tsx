import type { Health } from './resources';

const origins = ['Não arbitrada', 'Convencional', 'Divina', 'Solar'];
export function RegenerationEvidence({ health, disabled, review }: { health: Health; disabled: boolean; review: (change: Record<string, unknown>) => void }) {
  return <details><summary>Evidências de regeneração (mestre)</summary><p>Classifique somente evidência conhecida. Tipo Radiante não prova origem divina; registro solar continua inelegível. A classificação não cura nem reconstrói.</p>
    <form onSubmit={e => { e.preventDefault(); const d = new FormData(e.currentTarget); const reason = String(d.get('reason')); review({ action: 6, health: { action: 9, parcelIds: d.getAll('parcel').map(String), recovery: Number(d.get('origin')), origin: reason }, reason }); }}>
      {(health.parcels ?? []).filter(p => p.remaining > 0).map(p => <label className="checkbox" key={p.id}><input name="parcel" type="checkbox" value={p.id} />{p.origin}: {p.remaining} HP</label>)}
      <label>Origem comprovada<select name="origin">{origins.map((o, i) => <option key={o} value={i}>{o}</option>)}</select></label><label>Fonte da arbitragem<input name="reason" required /></label><button disabled={disabled}>Revisar classificação de parcelas</button>
    </form>
    <form onSubmit={e => { e.preventDefault(); const d = new FormData(e.currentTarget); const injury = health.injuries?.find(i => i.id === d.get('injury')); if (!injury) return;
      review({ action: 6, health: { action: 6, injury: { ...injury, regeneration: { kind: Number(d.get('kind')), origin: Number(d.get('origin')) } } }, reason: String(d.get('reason')) }); }}>
      <label>Ferimento registrado<select name="injury" required><option value="">Selecione</option>{health.injuries?.filter(i => i.regeneration?.reconstructed !== true).map(i => <option key={i.id} value={i.id}>{i.region}: {i.condition}</option>)}</select></label>
      <label>Classificação anatômica comprovada<select name="kind">{['Superficial', 'Fratura', 'Muscular grave', 'Mão/pé', 'Braço/perna', 'Órgão vital'].map((k, i) => <option key={k} value={i}>{k}</option>)}</select></label>
      <label>Origem anatômica comprovada<select name="origin">{origins.map((o, i) => <option key={o} value={i}>{o}</option>)}</select></label><label>Fonte anatômica<input name="reason" required /></label><button disabled={disabled}>Revisar evidência anatômica</button>
    </form>
  </details>;
}
