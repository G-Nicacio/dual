import { architectures, rarities, amount } from './cybernetics';
import type { CyberForm, CyberOutcome, CyberPiece as Piece } from './cyberRecipe';

const purposes = ['Civil', 'Profissional', 'Militar', 'Estético'];
const problems: Record<string, string> = {
  generation_cyber_unavailable: 'nada no catálogo cabe na raridade, no preço e nos filtros pedidos',
  cyber_innate_active: 'técnica inata ativa é incompatível com sistema operacional',
  cyber_origin_incompatible: 'esta origem não aceita cibernética',
  cyber_origin_requires_gm: 'esta origem precisa da sua autorização',
  cyber_quickhack_pool_short: 'o catálogo não tem operações suficientes para o sistema sorteado'
};

export function CyberRecipePanel({ form, problem, disabled, onChange }: { form: CyberForm; problem: string; disabled: boolean; onChange: (next: CyberForm) => void }) {
  const set = (next: Partial<CyberForm>) => onChange({ ...form, ...next });
  return <details>
    <summary>Cibernética dos NPCs</summary>
    <fieldset disabled={disabled}>
      <label><input type="checkbox" checked={form.on} onChange={e => set({ on: e.target.checked })} /> Sortear sistema e implantes do catálogo da campanha</label>
      {form.on && <>
        <label>Raridade máxima da cibernética<select value={form.rarity} onChange={e => set({ rarity: Number(e.target.value) })}>{rarities.map((name, i) => <option key={name} value={i}>{name}</option>)}</select></label>
        <label>Arquitetura do sistema<select value={form.architecture} onChange={e => set({ architecture: e.target.value })}><option value="">Qualquer uma</option>{architectures.map((name, i) => <option key={name} value={i}>{name}</option>)}</select></label>
        <label>Implantes, no máximo<input inputMode="numeric" value={form.implants} onChange={e => set({ implants: e.target.value })} /></label>
        <label>Peças lendárias, no máximo<input inputMode="numeric" value={form.legendary} onChange={e => set({ legendary: e.target.value })} /></label>
        <label>Teto de preço da cibernética em CR, opcional<input inputMode="decimal" value={form.price} onChange={e => set({ price: e.target.value })} /></label>
        <label>Chance de cibernética por NPC em %, em branco para todos<input inputMode="decimal" value={form.percent} onChange={e => set({ percent: e.target.value })} /></label>
        <label>Qualidade da busca da cibernética, de 0 a 100<input inputMode="numeric" value={form.quality} onChange={e => set({ quality: e.target.value })} /></label>
        <fieldset><legend>Só peças de uso, em branco para todos</legend>{purposes.map((name, i) => <label key={name}><input type="checkbox" checked={form.purposes.includes(i)} onChange={e => set({ purposes: e.target.checked ? [...form.purposes, i].sort() : form.purposes.filter(p => p !== i) })} /> {name}</label>)}</fieldset>
        <label><input type="checkbox" checked={form.approve} onChange={e => set({ approve: e.target.checked })} /> Autorizo em Híbridos e Profanos</label>
      </>}
    </fieldset>
    {problem && <p role="alert">{problem}</p>}
    <p className="muted">O preço é o de tabela com a raridade, sem a cirurgia. Nada é comprado: não sai dinheiro da ficha nem peça de loja. O Índice de Poder ainda não conta a cibernética.</p>
  </details>;
}

export function CyberPlanView({ outcome }: { outcome: CyberOutcome }) {
  if (!outcome.plan) return <p>Sem cibernética: {problems[outcome.problem ?? ''] ?? 'o conjunto sorteado foi recusado'}.</p>;
  const { plan } = outcome, line = (piece: Piece) => `${piece.name}, ${rarities[piece.rarity].toLowerCase()}, ${amount(piece.price)} CR`;
  return <div><h6>Cibernética</h6>
    <p>Sistema: {line(plan.system)}. Integração {amount(plan.integrationUsed)} de {amount(plan.integrationMaximum)}. Carga {amount(plan.charge)}. Total {amount(plan.totalPrice)} CR, sem a cirurgia.</p>
    {plan.implants.length > 0 ? <ul>{plan.implants.map(piece => <li key={piece.modelId}>{line(piece)}</li>)}</ul> : <p>Nenhum implante.</p>}
    {plan.quickhacks.length > 0 && <p>Operações: {plan.quickhacks.join(', ')}.</p>}
    {plan.mindPending && <p>Este sistema hospeda uma mente. A ficha dela é sua: crie na aba Cibernética depois de confirmar.</p>}
    {plan.notEvaluated.length > 0 && <p className="muted">A busca não sabe medir: {plan.notEvaluated.join(', ')}.</p>}
  </div>;
}
