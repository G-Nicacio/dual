import type { RegenerationView } from './combat';

export type RegenerationQuote = { requestedHp: number; maximumHp: number; healedHp: number; energyCost: number; allocations: { parcelId: string; hp: number }[]; injuryIds: string[]; mode: number; cerebral?: boolean | null };
export function RegenerationForm({ value, disabled, window, free = false, review }: { free?: boolean; value: RegenerationView; disabled: boolean; window?: { id: string; mode: number }; review: (request: unknown, free: boolean) => void }) {
  return <form aria-label={window ? 'Escolha de recuperação' : 'Regeneração deliberada'} onSubmit={e => {
    e.preventDefault(); const data = new FormData(e.currentTarget);
    const ordered = data.getAll('parcel').map(String).sort((a, b) => Number(data.get(`order-${a}`)) - Number(data.get(`order-${b}`)));
    review({ hp: Number(data.get('hp')), parcelIds: ordered, injuryIds: data.getAll('injury').map(String), ...(data.has('cerebral') ? { cerebral: true } : {}) }, data.has('free'));
  }}><p>Maestria {value.rank}. Limite deliberado: {value.deliberateLimit} HP. {value.automatic && `Automática: até ${value.automaticLimit} HP ao fim do turno normal, quando vivo.`} Referência energética: {value.reference}.</p>
    {window?.mode === 2 && <p>Recuperação vital antes da sobrevivência: taxa vital integral de 40% da referência (metade em Mestre), além do HP. Não usa bônus. Recusa ou insuficiência segue para a sobrevivência normal.</p>}
    {window?.mode === 3 && <p>Instinto de Sobrevivência: uma reação e um uso por descanso curto. Precisa terminar o golpe com HP positivo.</p>}
    <label>HP solicitado<input name="hp" type="number" min="0" step="1" defaultValue={value.deliberateLimit} required /></label>
    {value.parcels.map((p, i) => <div key={p.id}><label className="checkbox"><input name="parcel" type="checkbox" value={p.id} defaultChecked />Parcela {i + 1}: até {p.remaining} HP</label><label>Prioridade da parcela {i + 1}<input name={`order-${p.id}`} type="number" min="1" step="1" defaultValue={i + 1} required /></label></div>)}
    {!window && value.injuries.map(i => <label className="checkbox" key={i.id}><input name="injury" type="checkbox" value={i.id} />Reconstruir {i.region}: {['ferimento superficial', 'fratura', 'lesão muscular grave', 'mão/pé', 'braço/perna', 'órgão vital'][i.kind]}</label>)}
    {!window && value.cerebralAvailable && <label className="checkbox"><input name="cerebral" type="checkbox" />Recuperação cerebral especializada</label>}
    {!window && free && <label className="checkbox"><input name="free" type="checkbox" />Sem gastar ação, usando o talento</label>}
    {value.masterDescription && <p>{value.masterDescription}</p>}
    <p>A prévia calcula o HP efetivo e o pagamento possível. HP não reconstrói anatomia gratuitamente.</p>
    <button disabled={disabled || !value.available}>Revisar {window ? 'aceitação da recuperação' : 'regeneração deliberada'}</button>
  </form>;
}
