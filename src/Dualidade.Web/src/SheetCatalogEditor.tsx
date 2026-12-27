import { useRef, useState } from 'react';
import { api } from './api';
import { Confirmation } from './components';
import type { Command, Mesa, Talent, Mastery } from './mesa';
export function SheetCatalogEditor({ mesa, busy, command }: { mesa: Mesa; busy: boolean; command: (input: Command, revision?: number) => Promise<boolean> }) {
  const [error, setError] = useState('');
  const [loading, setLoading] = useState(false);
  const focus = useRef<HTMLButtonElement | null>(null);
  const [report, setReport] = useState<{ canImport: boolean; error?: string; consequences: string[]; records: { id: string; version: string; change: string; source: string; visibility: string; executor: string; gates: Record<string, number>; diagnostics: string[] }[] } | null>(null);
  const [draft, setDraft] = useState<{ input: Command; revision: number } | null>(null);
  async function prepare(nodes: Talent[], reason: string) {
    setError(''); setLoading(true); setReport(null);
    const revision = mesa.revision!;
    const input = { action: 15, talentCatalog: nodes, reason };
    try {
      const result = await api<NonNullable<typeof report>>(`/api/campaigns/${mesa.id}/catalog-dry-run`, { ...input, commandId: crypto.randomUUID(), expectedRevision: revision });
      setReport(result);
      if (result.canImport) setDraft({ input, revision });
      else setError('Lote recusado: ' + result.error);
    } catch (e) { setError(e instanceof Error ? e.message : 'Confira o lote.'); }
    finally { setLoading(false); }
  }
  return <section className="panel">
    {mesa.isGameMaster && report && <section aria-label="Diagnóstico de talentos"><h3>Dry-run de talentos</h3>{report.consequences.map(text => <p key={text}>{text}</p>)}{report.records.map((row, i) => <p key={i}>{row.id} · {row.version}: {{ new_record: 'Novo registro', new_revision: 'Nova revisão', identical: 'Idêntico', duplicate: 'Duplicado', revision_conflict: 'Conflito de revisão', draft_update: 'Atualização de rascunho', removed: 'Remoção', archived: 'Arquivada; aquisição antiga preservada' }[row.change] ?? row.change} · {row.source} · Visibilidade: {row.visibility} · Executor: {{ manual_description_only: 'Descrição manual', gm_executor_authorized: 'Operação autorizada pelo mestre', executor_authorization_required: 'Aguardando autorização operacional' }[row.executor] ?? row.executor} {row.diagnostics.join('; ')} · {Object.entries(row.gates).map(([key, value]) => ({ RecoveredSource: 'Fonte', AuthorRule: 'Regra autoral', PlaytestBaseline: 'Baseline', CompleteParameters: 'Parâmetros', TestedExecutor: 'Executor testado', EligibilityAndKnowledge: 'Elegibilidade/conhecimento', AutomaticUse: 'Uso automático', AutomaticGeneration: 'Geração' }[key] ?? key) + ': ' + (value === 1 ? 'confirmado' : value === 2 ? 'bloqueado' : 'desconhecido')).join('; ')}</p>)}</section>}
    {mesa.isGameMaster && draft && <Confirmation title={draft.input.action === 15 ? "Confirmar importação de talentos?" : "Confirmar autorização operacional?"} confirmLabel={draft.input.action === 15 ? "Confirmar talentos" : "Confirmar autorização"} pending={busy} returnFocusTo={focus} onClose={() => setDraft(null)} onConfirm={() => {
      void command(draft.input, draft.revision).then(ok => { if (ok) setDraft(null); else setError('Não foi possível confirmar. Confira acesso e revisão; repetir após falha de rede conserva o comando.'); });
    }}><>{error && <p role="alert">{error}</p>}<p>O dry-run não altera fichas. A confirmação revalida autoridade, revisão e o lote inteiro.</p></></Confirmation>}
<h2>Dados aprovados da ficha</h2><p>Os catálogos canônicos não foram reconstruídos. Importe apenas dados verificados com fonte e revisão. Definições compartilhadas não devem conter segredos de lore.</p>{error && <p role="alert" className="error">{error}</p>}
    <details><summary>Importar talentos verificados</summary><form onSubmit={event => {
      event.preventDefault(); const d = new FormData(event.currentTarget);
      try { const nodes = JSON.parse(String(d.get('catalog'))) as Talent[]; setError(''); focus.current = event.currentTarget.querySelector('button'); void prepare(nodes, String(d.get('reason'))); }
      catch { setError('O catálogo precisa ser um array JSON válido.'); }
    }}><label>Catálogo de talentos em JSON<textarea name="catalog" defaultValue={JSON.stringify(mesa.talentCatalog ?? [], null, 2)} required /></label><p className="muted">Campos: id, name, category, cost, minimumLevel, prerequisites, description, source, version, verified e public. Ciclos e dependências inexistentes são rejeitados. Nós reservados ficam fora da automação e da visão do jogador. typedPrerequisites registra requisitos fora da árvore, com fonte e texto originais. Requisito de classe pode ser publicado e é conferido na compra; requisito de capacidade só entra em rascunho reservado (verified=false, public=false) e não habilita aquisição.</p><label>Fonte / motivo da importação<input name="reason" required maxLength={1000} /></label><button disabled={busy || loading}>Validar e importar talentos</button></form></details>
    {mesa.isGameMaster && <details><summary>Revisões e autorização operacional de talentos</summary><p>Aprovar uma descrição não habilita automaticamente efeitos. A autorização abaixo é uma decisão explícita do mestre para a revisão e não comprova cânone, baseline ou geração. Aquisições permanentes anteriores não são recalculadas ao revogar novas execuções.</p><form aria-label="Autorizar todos os talentos" onSubmit={event => { event.preventDefault(); setDraft({ input: { action: 23, reason: String(new FormData(event.currentTarget).get('reason')) }, revision: mesa.revision! }); }}><p>Autoriza de uma vez todos os talentos vigentes que o sistema sabe executar. Os que dependem do mestre ficam de fora, e você pode revogar qualquer um depois.</p><label>Motivo da autorização geral<input name="reason" required maxLength={1000} /></label><button disabled={busy}>Autorizar todos os talentos</button></form>{[...mesa.talentCatalog ?? [], ...mesa.talentRevisionHistory ?? []].map(node => <form key={node.id + '/' + node.version} onSubmit={event => { event.preventDefault(); const reason = String(new FormData(event.currentTarget).get('reason')); const authorized = mesa.talentExecutorAuthorizations?.some(a => a.definition.id === node.id && a.definition.version === node.version); setDraft({ input: { action: authorized ? 24 : 23, talentPin: { id: node.id, version: node.version }, reason }, revision: mesa.revision! }); }}><p>{node.name} · {node.id}/{node.version} · {mesa.talentRevisionHistory?.some(h => h.id === node.id && h.version === node.version) ? 'Histórico imutável' : 'Vigente'}</p><label>Motivo da autorização operacional<input name="reason" required maxLength={1000} /></label><button disabled={busy}>{mesa.talentExecutorAuthorizations?.some(a => a.definition.id === node.id && a.definition.version === node.version) ? 'Revogar executor' : 'Autorizar executor'}</button></form>)}</details>}
    <details><summary>Custos de compra de rank de maestria</summary><form onSubmit={event => {
      event.preventDefault(); const d = new FormData(event.currentTarget); const costs = String(d.get('costs')).split(',').map(v => Number(v.trim()));
      void command({ action: 16, masteryRankCosts: costs, reason: String(d.get('reason')) });
    }}><p>Conversão ainda depende de decisão. Nenhum custo é assumido por padrão. Esta configuração registra uma decisão explícita do mestre para a campanha.</p><label>Custos para ranks 0,1,2,3,4,5<input name="costs" placeholder="0, custo1, custo2, custo3, custo4, custo5" defaultValue={mesa.masteryRankCosts?.join(',') ?? ''} required /></label><label>Decisão / fonte dos custos<input name="reason" required maxLength={1000} /></label><button disabled={busy}>Registrar custos aprovados</button></form></details>
    <details><summary>Grupos individuais ou compartilhados adicionais</summary><form onSubmit={event => {
      event.preventDefault(); const d = new FormData(event.currentTarget);
      try { const nodes = JSON.parse(String(d.get('groups'))) as Mastery[]; setError(''); void command({ action: 17, masteryCatalog: nodes, reason: String(d.get('reason')) }); }
      catch { setError('Os grupos precisam ser um array JSON válido.'); }
    }}><label>Grupos adicionais em JSON<textarea name="groups" defaultValue="[]" required /></label><p className="muted">Campos: id, name, conventional, shared, source e public. Só importe grupos já aprovados e compartilháveis (public=true). Um ID representa o grupo compartilhado; manifestações individuais recebem IDs distintos. Benefícios de técnicas não são deduzidos de um bônus universal.</p><label>Fonte / aprovação<input name="reason" required maxLength={1000} /></label><button disabled={busy}>Importar grupos confirmados</button></form></details>
  </section>;
}
