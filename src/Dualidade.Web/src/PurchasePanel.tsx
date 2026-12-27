import type { Market } from './economy';
import type { PurchaseForm, PurchasePlan } from './purchase';
import { refusal } from './api';

const money = (value: number) => `${value.toLocaleString('pt-BR')} CR`;
export function PurchasePanel({ markets, form, problem, disabled, onChange }: { markets: Market[]; form: PurchaseForm; problem: string; disabled: boolean; onChange: (next: PurchaseForm) => void }) {
  return <details><summary>Comprar do estoque da campanha</summary>
    {markets.length === 0 ? <p>Nenhum mercado na economia desta campanha. Sem compra, as peças entram direto no inventário.</p> : <fieldset disabled={disabled}>
      <label className="checkbox"><input type="checkbox" checked={form.on} onChange={e => onChange({ ...form, on: e.target.checked })} />Comprar equipamento e cibernética destes NPCs nos mercados</label>
      {form.on && <><fieldset><legend>Mercados que vendem para eles</legend>{markets.map(m => <label className="checkbox" key={m.id}><input type="checkbox" checked={form.markets.includes(m.id)} onChange={e => onChange({ ...form, markets: e.target.checked ? [...form.markets, m.id] : form.markets.filter(id => id !== m.id) })} />{m.name}</label>)}</fieldset>
        <label>Dinheiro inicial de cada NPC em CR<input inputMode="numeric" value={form.budget} onChange={e => onChange({ ...form, budget: e.target.value })} /></label></>}
    </fieldset>}
    {problem && <p role="alert">{problem}</p>}
    <p className="muted">A prévia não gasta nada. Ao confirmar, cada peça sai do estoque pelo menor preço entre os mercados marcados, e o que sobrar fica na carteira do NPC.</p>
  </details>;
}
export function PurchasePlanView({ plan }: { plan: PurchasePlan }) {
  return <div><h6>Compra do estoque</h6>
    {plan.lines.length > 0 ? <ul>{plan.lines.map((line, i) => <li key={i}>{line.quantity > 1 && `${line.quantity} × `}{line.name}, {line.market}: {money(line.total)}</li>)}</ul> : <p>Nenhuma peça comprada.</p>}
    <p>Total {money(plan.total)}. Sobra {money(plan.left)}.</p>{plan.problem && <p role="alert">Esta ficha não pode ser confirmada assim: {refusal(plan.problem)}</p>}
  </div>;
}
