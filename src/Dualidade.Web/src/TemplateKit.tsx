import { useState } from 'react';
import { api } from './api';
import { checkSet, type EquipmentRecipe } from './equipmentSets';
import type { ReusableSet, SetPage } from './reusableSets';
import { checkTalentSet, type TalentRecipe } from './talentPreferences';
import { kitNames, kitParts, setText, type KitPart, type TemplateKit, type TemplateSet } from './templateLibrary';

const libraries: Record<KitPart, string> = { equipment: 'equipment-sets', talents: 'talent-sets', archetype: 'archetype-sets' };
const key = (set: TemplateSet) => `${set.setId}:${set.revision}`;
const message = (error: unknown) => error instanceof Error ? error.message : 'Não foi possível ler os conjuntos.';

// Lista até o fim de cada biblioteca: um conjunto que ficasse em outra página pareceria não existir.
async function readSets(campaign: string, revision: number, part: KitPart): Promise<TemplateSet[]> {
  const found: TemplateSet[] = [];
  for (let after: string | null = null, first = true; first || after; first = false) {
    const page: SetPage<unknown> = await api(`/api/campaigns/${campaign}/generation/${libraries[part]}${after ? `?after=${encodeURIComponent(after)}` : ''}`);
    if (page.currentCampaignRevision !== revision) throw new Error('A campanha mudou. Atualize a tela antes de escolher conjuntos.');
    found.push(...page.items.filter(item => item.recipe && item.name).map(({ setId, revision: version, name, latestRevision }) => ({ setId, revision: version, name, latestRevision })));
    after = page.next;
  }
  return found;
}

// D09-158: o template cita conjuntos já guardados. Nada é copiado nem aplicado aqui.
export function TemplateKitChoice({ campaign, revision, disabled, kit, onChange }: { campaign: string; revision: number; disabled: boolean; kit: TemplateKit; onChange: (kit: TemplateKit) => void }) {
  const [sets, setSets] = useState<Record<KitPart, TemplateSet[]> | null>(null), [busy, setBusy] = useState(false), [error, setError] = useState('');
  async function list() {
    setBusy(true); setError('');
    try { const [equipment, talents, archetype] = await Promise.all(kitParts.map(part => readSets(campaign, revision, part))); setSets({ equipment, talents, archetype }); }
    catch (e) { setError(message(e)); } finally { setBusy(false); }
  }
  return <fieldset disabled={disabled || busy}><legend>Conjuntos que acompanham (opcional)</legend>
    <p className="muted">O template pode citar um equipamento, preferências de talento e um arquétipo já guardados, cada um na versão escolhida. Eles não entram na receita nem são herdados das bases; na preparação, você usa com um botão.</p>
    <button type="button" onClick={() => void list()}>Listar conjuntos guardados</button>
    {error && <p className="error" role="alert">{error}</p>}
    {kitParts.map(part => {
      const chosen = kit[part], known = sets?.[part] ?? [], options = chosen && !known.some(item => key(item) === key(chosen)) ? [chosen, ...known] : known;
      return options.length > 0 && <label key={part}>{kitNames[part]} do template<select value={chosen ? key(chosen) : ''} onChange={e => onChange({ ...kit, [part]: options.find(item => key(item) === e.target.value) })}>
        <option value="">Nenhum</option>{options.map(item => <option key={key(item)} value={key(item)}>{setText(item)}</option>)}</select></label>;
    })}
    {sets && kitParts.every(part => sets[part].length === 0) && <p role="status">Nenhum conjunto guardado nesta campanha ainda.</p>}
  </fieldset>;
}

// Na preparação: um botão por conjunto, sempre na versão que o template cita.
export function TemplateKitUse({ campaign, revision, disabled, name, kit, onEquipment, onTalents }: { campaign: string; revision: number; disabled: boolean; name: string; kit: TemplateKit;
  onEquipment: (recipe: EquipmentRecipe) => void; onTalents: (recipe: TalentRecipe) => void }) {
  const [busy, setBusy] = useState(false), [error, setError] = useState(''), [status, setStatus] = useState('');
  async function use<Recipe>(part: KitPart, check: (value: ReusableSet<Recipe>) => ReusableSet<Recipe>, take: (recipe: Recipe) => void) {
    const pin = kit[part]!; setBusy(true); setError(''); setStatus('');
    try {
      const item = check(await api<ReusableSet<Recipe>>(`/api/campaigns/${campaign}/generation/${libraries[part]}/${pin.setId}/revisions/${pin.revision}?expectedCampaignRevision=${revision}`));
      if (item.setId !== pin.setId || item.revision !== pin.revision) throw new Error('A resposta não corresponde à versão citada pelo template.');
      if (!item.recipe) throw new Error('Este conjunto não pode ser usado agora. A escolha anterior continua como estava.');
      take(item.recipe); setStatus(`${kitNames[part]}: ${setText(pin)} levado para a preparação no lugar da escolha anterior.`);
    } catch (e) { setError(message(e)); } finally { setBusy(false); }
  }
  return <section aria-label="Conjuntos do template"><h4>Conjuntos de “{name}”</h4>
    <p className="muted">O template cita estes conjuntos. Usar só preenche a escolha abaixo; nada é entregue antes da confirmação.</p>
    <div className="actions">
      {kit.equipment && <button type="button" disabled={disabled || busy} onClick={() => void use('equipment', checkSet, onEquipment)}>Usar o equipamento {setText(kit.equipment)}</button>}
      {kit.talents && <button type="button" disabled={disabled || busy} onClick={() => void use('talents', checkTalentSet, onTalents)}>Usar as preferências de talento {setText(kit.talents)}</button>}
    </div>
    {kit.archetype && <p className="muted">Arquétipo: {setText(kit.archetype)}. Os números dele já estão na receita.</p>}
    {error && <p className="error" role="alert">{error}</p>}{status && <p role="status">{status}</p>}
  </section>;
}
