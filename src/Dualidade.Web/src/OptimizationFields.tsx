import { useRef, useState, type ChangeEvent } from 'react';
import { api } from './api';
import type { Definition, Model } from './assets';
import { checkSet, type EquipmentRecipe } from './equipmentSets';
import { conventionalMasteries } from './generationReview';
import { capabilityAnchors, focusKeys, focusNames, optimizationPresets, setAnchor, weaponAnchor } from './optimization';
import type { ReusableSet, SetPage } from './reusableSets';

// O atalho e o número dizem a mesma coisa; quem vale é o número, e em branco a escolha inteligente fica desligada.
export function OptimizationFields({ attributes, models = [], definitions = [], campaign }: { attributes: string[]; models?: Model[]; definitions?: Definition[]; campaign: string }) {
  const [note, setNote] = useState('');
  const [sets, setSets] = useState<ReusableSet<EquipmentRecipe>[] | null>(null), [setsError, setSetsError] = useState('');
  const capabilities = capabilityAnchors(definitions);
  const weapons = models.filter(model => model.weapon);
  const box = useRef<HTMLFieldSetElement>(null);
  const field = (name: string) => box.current!.querySelector<HTMLInputElement | HTMLSelectElement>(`[name="${name}"]`)!;
  function choose(event: ChangeEvent<HTMLSelectElement>) {
    if (event.target.value === 'own') field('smartQuality').focus();
    else field('smartQuality').value = event.target.value;
  }
  // A lista só preenche os dois campos: a receita guarda atributo e maestria, não a arma, e o equipamento continua escolhido à parte.
  function fit(event: ChangeEvent<HTMLSelectElement>) {
    const weapon = weapons.find(model => JSON.stringify([model.id, model.version]) === event.target.value)?.weapon;
    if (!weapon) { setNote(''); return; }
    const anchor = weaponAnchor(weapon, attributes, Object.keys(conventionalMasteries));
    field('smartAttribute').value = anchor.attribute; field('smartMastery').value = anchor.mastery;
    setNote(`Atributo e maestria preenchidos com os desta arma. ${anchor.note}`.trim());
  }
  async function readSets() {
    setSetsError('');
    try {
      const found: ReusableSet<EquipmentRecipe>[] = [];
      for (let after: string | null = ''; after !== null;) {
        const page: SetPage<EquipmentRecipe> = await api(`/api/campaigns/${campaign}/generation/equipment-sets${after ? `?after=${encodeURIComponent(after)}` : ''}`);
        found.push(...page.items.map(checkSet).filter(item => item.recipe)); after = page.next;
      }
      setSets(found);
    } catch (e) { setSetsError(e instanceof Error ? e.message : 'Não foi possível ler os conjuntos.'); }
  }
  function fitSet(event: ChangeEvent<HTMLSelectElement>) {
    const recipe = sets?.find(item => item.setId === event.target.value)?.recipe;
    if (!recipe) { setNote(''); return; }
    // Mão principal e secundária. O que está na mochila não é o golpe dele.
    const held = recipe.items.filter(item => item.placement === 1 || item.placement === 2).flatMap(item => weapons.find(model => model.id === item.modelId && model.version === item.version)?.weapon ?? []);
    const anchor = setAnchor(held, attributes, Object.keys(conventionalMasteries));
    field('smartAttribute').value = anchor.attribute; field('smartMastery').value = anchor.mastery;
    setNote(`Conjunto lido. ${anchor.note || 'Atributo e maestria preenchidos com os das armas dele.'}`);
  }
  function fitCapability(event: ChangeEvent<HTMLSelectElement>) {
    const chosen = capabilities.find(item => item.key === event.target.value);
    if (!chosen) { setNote(''); return; }
    field('smartAttribute').value = String(chosen.attribute); field('smartMastery').value = '';
    setNote(`${chosen.name} usa ${attributes[chosen.attribute]}, e o ataque medido passa a ser com esse atributo. Isto não ensina a capacidade: papel, limites e Vox continuam sendo escolhidos nos campos deles.`);
  }
  function edited(event: ChangeEvent<HTMLInputElement>) {
    field('smartPreset').value = Object.hasOwn(optimizationPresets, event.target.value) ? event.target.value : 'own';
  }
  return <fieldset ref={box}><legend>Escolha inteligente</legend>
    <label>Montar a ficha para funcionar bem<select name="smartPreset" defaultValue="" onChange={choose}>
      {Object.entries(optimizationPresets).sort(([a], [b]) => (a === '' ? -1 : a === 'own' ? 101 : Number(a)) - (b === '' ? -1 : b === 'own' ? 101 : Number(b)))
        .map(([value, name]) => <option key={value} value={value}>{name}{Number(value) > 0 ? ` (${value}%)` : ''}</option>)}
    </select></label>
    <p className="muted">Depois do sorteio, troca pontos de atributo, perícia e maestria de lugar para o conjunto render mais em combate e fora dele. Não dá ponto a ninguém, respeita limites e travas, e não promete a melhor ficha possível.</p>
    <details><summary>Ajustes da escolha inteligente</summary>
      <label>Qualidade, em %<input name="smartQuality" type="number" min="0" max="100" step="1" onChange={edited} /></label>
      <label>Coerência com o sorteio, em %<input name="smartCoherence" type="number" min="0" max="100" step="1" defaultValue="50" /></label>
      <label>Sinergia entre talentos, em %<input name="smartSynergy" type="number" min="0" max="100" step="1" defaultValue="0" aria-describedby="smart-synergy-help" /></label>
      <p id="smart-synergy-help" className="muted">Acima de zero, talentos que rendem mais juntos saem mais vezes, e os que se atrapalham saem menos vezes juntos. Zero avalia cada talento sozinho. Nenhum par é garantido.</p>
      <label>Esforço da busca<select name="smartEffort" defaultValue="quick"><option value="quick">Rápido, para muitos NPCs</option><option value="careful">Cuidadoso, para NPCs importantes</option></select></label>
      <fieldset className="generation-limits generation-limits-masteries"><legend>O que importa neste NPC, de 0 a 10</legend>
        {focusKeys.map(key => <div key={key}><span>{focusNames[key]}</span>
          <input name={`smartFocus-${key}`} type="number" min="0" max="10" step="1" defaultValue="1" aria-label={`Foco em ${focusNames[key]}`} /></div>)}
      </fieldset>
      {weapons.length > 0 && <label>Montar em torno de uma arma do catálogo (opcional)<select defaultValue="" onChange={fit}><option value="">Nenhuma</option>
        {weapons.map(model => <option key={JSON.stringify([model.id, model.version])} value={JSON.stringify([model.id, model.version])}>{model.name} ({model.version})</option>)}</select></label>}
      {weapons.length > 0 && (sets === null ? <button type="button" onClick={() => void readSets()}>Usar um conjunto guardado como base</button>
        : sets.length === 0 ? <p className="muted">Nenhum conjunto de equipamento guardado nesta campanha.</p>
          : <label>Montar em torno de um conjunto guardado (opcional)<select defaultValue="" onChange={fitSet}><option value="">Nenhum</option>{sets.map(item => <option key={item.setId} value={item.setId}>{item.name}</option>)}</select></label>)}
      {setsError && <p role="alert">{setsError}</p>}
      <label>Montar em torno de uma capacidade ou técnica (opcional)<select defaultValue="" onChange={fitCapability}><option value="">Nenhuma</option>
        {capabilities.map(item => <option key={item.key} value={item.key}>{item.name}</option>)}</select></label>
      <p className="muted" role="status">{note || 'A escolha só preenche os dois campos abaixo; vale a última. Nada entra no equipamento nem na ficha por aqui.'}</p>
      <label>Atributo do ataque<select name="smartAttribute" defaultValue=""><option value="">O melhor entre Força, Velocidade e Precisão</option>
        {attributes.map((name, kind) => <option key={name} value={kind}>{name}</option>)}</select></label>
      <label>Maestria do ataque<select name="smartMastery" defaultValue=""><option value="">A melhor que ele tiver</option>
        {Object.entries(conventionalMasteries).map(([id, name]) => <option key={id} value={id}>{name}</option>)}</select></label>
      <p className="muted">Qualidade diz quanto do ganho encontrado vale; esforço diz quantas contas são feitas para procurar. Coerência alta mantém os atributos e as perícias perto do que saiu no sorteio. As contas usam um oponente espelho: mesmo nível e Potencial, pontos divididos por igual e sem equipamento. Na ficha integral, os talentos que mais ajudam este NPC saem com mais frequência, sem mexer nos que você marcou. Entre as armas que você indicar, da mesma raridade, a que causa mais dano nas mãos dele sai mais. Armadura e escudo não entram na conta.</p>
    </details>
  </fieldset>;
}
