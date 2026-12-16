import { useState } from 'react';
import type { Command, Mesa, Talent, Mastery } from './mesa';
export function SheetCatalogEditor({ mesa, busy, command }: { mesa: Mesa; busy: boolean; command: (input: Command) => Promise<boolean> }) {
  const [error, setError] = useState('');
  return <section className="panel"><h2>Dados aprovados da ficha</h2><p>Os catálogos canônicos não foram reconstruídos. Importe apenas dados verificados com fonte e revisão. Definições compartilhadas não devem conter segredos de lore.</p>{error && <p role="alert" className="error">{error}</p>}
    <details><summary>Importar talentos verificados</summary><form onSubmit={event => {
      event.preventDefault(); const d = new FormData(event.currentTarget);
      try { const nodes = JSON.parse(String(d.get('catalog'))) as Talent[]; setError(''); void command({ action: 15, talentCatalog: nodes, reason: String(d.get('reason')) }); }
      catch { setError('O catálogo precisa ser um array JSON válido.'); }
    }}><label>Catálogo de talentos em JSON<textarea name="catalog" defaultValue={JSON.stringify(mesa.talentCatalog ?? [], null, 2)} required /></label><p className="muted">Campos: id, name, category, cost, minimumLevel, prerequisites, description, source, version, verified e public. Ciclos e dependências inexistentes são rejeitados. Nós reservados ficam fora da automação e da visão do jogador. typedPrerequisites registra requisitos não-ID apenas em rascunhos reservados (verified=false, public=false), com fonte e texto originais. Não habilita aquisição.</p><label>Fonte / motivo da importação<input name="reason" required maxLength={1000} /></label><button disabled={busy}>Validar e importar talentos</button></form></details>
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
