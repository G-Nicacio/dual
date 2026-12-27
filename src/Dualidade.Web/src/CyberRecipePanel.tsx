import { architectures, rarities, amount, type CyberModel } from './cybernetics';
import { cyberProblems, cyberTally, type CyberForm, type CyberOutcome, type CyberPiece as Piece } from './cyberRecipe';

const purposes = ['Civil', 'Profissional', 'Militar', 'Estético'];

export function CyberRecipePanel({ models, form, problem, disabled, onChange }: { models: CyberModel[]; form: CyberForm; problem: string; disabled: boolean; onChange: (next: CyberForm) => void }) {
  const set = (next: Partial<CyberForm>) => onChange({ ...form, ...next });
  // A última revisão conferida de cada sistema, como no sorteio.
  const systems = [...new Map(models.filter(m => m.kind === 0 && m.verified).map(m => [m.id, m])).values()];
  return <details>
    <summary>Cibernética dos NPCs</summary>
    <fieldset disabled={disabled}>
      <label><input type="checkbox" checked={form.on} onChange={e => set({ on: e.target.checked })} /> Sortear sistema e implantes do catálogo da campanha</label>
      {form.on && <>
        <label>Raridade máxima da cibernética<select value={form.rarity} onChange={e => set({ rarity: Number(e.target.value) })}>{rarities.map((name, i) => <option key={name} value={i}>{name}</option>)}</select></label>
        <label>Arquitetura do sistema<select value={form.architecture} onChange={e => set({ architecture: e.target.value })}><option value="">Qualquer uma</option>{architectures.map((name, i) => <option key={name} value={i}>{name}</option>)}</select></label>
        <label>Sistema operacional<select value={form.system} onChange={e => set({ system: e.target.value, systemRarity: '' })}><option value="">Sortear</option>{systems.map(m => <option key={m.id} value={m.id}>{m.name}</option>)}</select></label>
        {form.system !== '' && <label>Raridade do sistema<select value={form.systemRarity} onChange={e => set({ systemRarity: e.target.value })}><option value="">Sortear</option>{(systems.find(m => m.id === form.system)?.rarities ?? []).map(r => <option key={r} value={r}>{rarities[r]}</option>)}</select></label>}
        <label>Implantes, no máximo<input inputMode="numeric" value={form.implants} onChange={e => set({ implants: e.target.value })} /></label>
        <label>Peças lendárias, no máximo, contando o sistema<input inputMode="numeric" value={form.legendary} onChange={e => set({ legendary: e.target.value })} /></label>
        <label>Preço máximo do conjunto de cada NPC em CR, opcional<input inputMode="decimal" value={form.price} onChange={e => set({ price: e.target.value })} /></label>
        <label>Chance de cibernética por NPC em %, em branco para todos<input inputMode="decimal" value={form.percent} onChange={e => set({ percent: e.target.value })} /></label>
        <label>Qualidade da busca da cibernética, de 0 a 100<input inputMode="numeric" value={form.quality} onChange={e => set({ quality: e.target.value })} /></label>
        <fieldset><legend>Só peças de uso, em branco para todos</legend>{purposes.map((name, i) => <label key={name}><input type="checkbox" checked={form.purposes.includes(i)} onChange={e => set({ purposes: e.target.checked ? [...form.purposes, i].sort() : form.purposes.filter(p => p !== i) })} /> {name}</label>)}</fieldset>
        <label><input type="checkbox" checked={form.approve} onChange={e => set({ approve: e.target.checked })} /> Autorizo em Híbridos e Profanos</label>
      </>}
    </fieldset>
    {problem && <p role="alert">{problem}</p>}
    <p className="muted">O preço máximo limita a soma de tabela do sistema e dos implantes de um NPC, com a raridade e sem a cirurgia. Não é orçamento do lote: dinheiro e estoque só saem se você pedir a compra abaixo. Num sistema de Intrusão, cada operação da mesma raridade tem a mesma chance; fabricante e país ainda não pesam. O Índice de Poder conta o que a cibernética dá o tempo todo, sem o que precisa ser ligado.</p>
  </details>;
}

// Três números diferentes: em quem a sorte caiu, em quantos o corpo ou o catálogo recusou, e quantos ficaram com a cibernética.
export function CyberTally({ outcomes, percent }: { outcomes: (CyberOutcome | undefined)[]; percent?: number }) {
  const { drawn, installed, refused } = cyberTally(outcomes), total = outcomes.length, lost = refused.reduce((sum, row) => sum + row.count, 0);
  return <p>Cibernética{percent !== undefined && `, ${percent.toLocaleString('pt-BR', { maximumFractionDigits: 4 })}% por NPC`}: sorteada para {drawn} de {total}, instalada em {installed}{lost > 0 && `, recusada em ${lost} (${refused.map(row => `${row.count}: ${row.reason}`).join('; ')})`}.</p>;
}

export function CyberPlanView({ outcome }: { outcome: CyberOutcome }) {
  if (!outcome.plan) return <p>Sem cibernética: {cyberProblems[outcome.problem ?? ''] ?? 'o conjunto sorteado foi recusado'}.</p>;
  const { plan } = outcome, line = (piece: Piece) => `${piece.name}, ${rarities[piece.rarity].toLowerCase()}, ${amount(piece.price)} CR`;
  return <div><h6>Cibernética</h6>
    <p>Sistema: {line(plan.system)}. Integração {amount(plan.integrationUsed)} de {amount(plan.integrationMaximum)}. Carga {amount(plan.charge)}. Total {amount(plan.totalPrice)} CR, sem a cirurgia.</p>
    {plan.implants.length > 0 ? <ul>{plan.implants.map(piece => <li key={piece.modelId}>{line(piece)}</li>)}</ul> : <p>Nenhum implante.</p>}
    {plan.quickhacks.length > 0 && <p>Operações: {plan.quickhacks.map(h => h.name).join(', ')}.</p>}
    {plan.mindPending && <p>Este sistema hospeda uma mente. A ficha dela é sua: crie na aba Cibernética depois de confirmar.</p>}
    {plan.notEvaluated.length > 0 && <p className="muted">A busca não sabe medir: {plan.notEvaluated.join(', ')}.</p>}
  </div>;
}
